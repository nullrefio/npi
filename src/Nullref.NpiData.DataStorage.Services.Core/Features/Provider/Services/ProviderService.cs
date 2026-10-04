using System.Linq.Expressions;
using NodaTime;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;

public interface IProviderService
{
    /// <summary>The multi-dimensional provider search.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<ProviderListModel>> Get(ProviderListQueryModel query);

    /// <summary>One provider by NPI, with every stored field.</summary>
    [QueryMethod("Find")]
    Task<ProviderModel> Get(string npi);

    /// <summary>Several providers by NPI in one query. NPIs that are not found are simply absent.</summary>
    [QueryMethod("FindMany")]
    Task<ListItemsModel<ProviderModel>> Get(ProviderBatchQueryModel query);

    /// <summary>True when the NPI belongs to an active provider with that last name.</summary>
    [QueryMethod("Verify")]
    Task<ProviderVerifyResultModel> Verify(ProviderVerifyModel model);
}

/// <summary>
/// Reads the provider registry. Everything is a query: the data only changes through the importer.
/// </summary>
/// <remarks>
/// <para>
/// <b>Search shape.</b> <see cref="ProviderBaseQuery"/> ANDs every supplied dimension into one SQL statement.
/// Child-table filters (taxonomy, license) are <c>EXISTS</c> subqueries, never joins, so a provider with 15
/// taxonomy slots is still one row. Text filters go through <see cref="DbExtensions.WhereContainsCi{T}"/> /
/// <see cref="DbExtensions.WhereStartsWithCi{T}"/>, which re-collate to <c>C</c> for <c>ILIKE</c> so the
/// trigram indexes apply (see <c>DataStorage/AGENTS.md</c>).
/// </para>
/// <para>
/// <b>Free text.</b> Exactly 10 digits is an NPI lookup. Anything else is split into words (at most
/// <see cref="ProviderListQueryModel.MaxSearchTokens"/>) and every word must appear in the first name, last name
/// or organisation name (and the other names when asked), so "john smith" and "smith, john" both work.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ProviderService : ServiceBase, IProviderService
{
    private readonly ITaxonomyService _taxonomyService;

    public ProviderService(IServiceConfiguration serviceConfiguration, ITaxonomyService taxonomyService)
        : base(serviceConfiguration)
    {
        _taxonomyService = taxonomyService;
    }

    public async Task<PaginatedResponseModel<ProviderListModel>> Get(ProviderListQueryModel query)
    {
        query.Validate();
        var lambda = await ProviderBaseQuery(query);
        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);
        var names = await _taxonomyService.GetDisplayNames();

        var page = await lambda
            .WithProviderListIncludes()
            .Mapper(query, x => x.ToListModel(names))
            .ApplySort()
            .ToPagedModel(cacher);
        return await MarkExcluded(page);
    }

    public async Task<ProviderModel> Get(string npi)
    {
        npi = (npi ?? string.Empty).Trim();
        if (!NpiValidator.IsValid(npi))
            throw new RequestValidationException(nameof(npi), "The NPI must be 10 digits with a valid check digit.");

        var names = await _taxonomyService.GetNames();
        var provider = await _context.Provider.AsNoTracking()
            .WithProviderIncludes()
            .FirstOrDefaultAsync(x => x.Npi == npi)
            .ThrowIfNotFoundAsync(nameof(_context.Provider));
        var facilities = await FacilityLookup([provider]);
        return provider.ToModel(names, facilities, Today());
    }

    public async Task<ListItemsModel<ProviderModel>> Get(ProviderBatchQueryModel query)
    {
        query.Validate();
        var npis = query.NpiFilter.Select(x => x.Trim()).Distinct().ToList();
        var names = await _taxonomyService.GetNames();

        var providers = await _context.Provider.AsNoTracking()
            .WithProviderIncludes()
            .Where(x => npis.Contains(x.Npi))
            .OrderBy(x => x.Npi)
            .ToListAsync();
        var facilities = await FacilityLookup(providers);
        var today = Today();

        return new ListItemsModel<ProviderModel>
        {
            Items = providers.Select(x => x.ToModel(names, facilities, today)).ToList(),
        };
    }

    private LocalDate Today() => LocalDate.FromDateTime(_dateService.CurrentDate);

    /// <summary>Sets <see cref="ProviderListModel.IsExcluded"/> for one page of results: one query on the page's NPIs, never one per row.</summary>
    private async Task<PaginatedResponseModel<ProviderListModel>> MarkExcluded(PaginatedResponseModel<ProviderListModel> page)
    {
        var npis = page.Items.Select(x => x.Npi).ToList();
        if (npis.Count == 0)
        {
            return page;
        }

        var excluded = (await _context.ProviderExclusion.AsNoTracking()
            .Where(x => x.ReinstatementDate == null && npis.Contains(x.Provider.Npi))
            .Select(x => x.Provider.Npi)
            .Distinct()
            .ToListAsync()).ToHashSet(StringComparer.Ordinal);
        foreach (var item in page.Items)
        {
            item.IsExcluded = excluded.Contains(item.Npi);
        }

        return page;
    }

    /// <summary>The facility lookup rows for every CCN the providers are affiliated with (one query). A CCN with no row is simply absent.</summary>
    private async Task<IReadOnlyDictionary<string, DbEntity.Facility>> FacilityLookup(IEnumerable<DbEntity.Provider> providers)
    {
        var ccns = providers.SelectMany(x => x.FacilityAffiliationList).Select(x => x.FacilityCcn).Distinct().ToList();
        if (ccns.Count == 0)
        {
            return new Dictionary<string, DbEntity.Facility>();
        }

        return (await _context.Facility.AsNoTracking().Where(x => ccns.Contains(x.Ccn)).ToListAsync()).ToDictionary(x => x.Ccn, StringComparer.Ordinal);
    }

    public async Task<ProviderVerifyResultModel> Verify(ProviderVerifyModel model)
    {
        model.Validate();
        var npi = model.Npi.Trim();

        var matches = _context.Provider.AsNoTracking()
            .Where(x => x.Npi == npi)
            .WhereActive()
            .WhereEqualsCi(_context.Database, model.LastName.Trim(), x => x.LastName);
        var isMatch = await matches.AnyAsync();

        // Only for a verified NPI + name: a mismatch answers false to both, so nothing is revealed about an NPI that was not named correctly.
        var isExcluded = isMatch && await matches.AnyAsync(x => x.ExclusionList.Any(e => e.ReinstatementDate == null));

        return new ProviderVerifyResultModel { IsMatch = isMatch, IsExcluded = isExcluded };
    }

    /// <summary>
    /// The search chain. The status filter and the exact NPI come first, then the filters in the order of
    /// how much they usually narrow. PostgreSQL plans it as one statement either way; the order is for the reader.
    /// </summary>
    private async Task<IQueryable<DbEntity.Provider>> ProviderBaseQuery(ProviderListQueryModel query)
    {
        var db = _context.Database;
        var search = query.Search?.Trim();
        var searchIsNpi = NpiValidator.IsTenDigits(search);
        var npiFilter = query.NpiFilter?.Select(x => x.Trim()).Distinct().ToList();

        var source = _context.Provider.AsNoTracking()
            .WhereStatus(query.Status)
            .WhereNotNull(searchIsNpi ? search : null, value => x => x.Npi == value)
            .WhereAnyMatch(npiFilter, x => x.Npi)
            .WhereAnyMatch(query.EntityTypeFilter, x => x.EntityType)
            .WhereAnyMatch(query.SexFilter, x => x.Sex)
            .WhereAnyMatch(NormalizedCredentials(query.CredentialFilter), x => x.CredentialNormalized);

        // Free text: every word must appear in one of the name columns.
        if (!searchIsNpi)
        {
            foreach (var token in Tokens(search))
            {
                source = query.IncludeOtherNames
                    ? source.WhereContainsCi(db, token, x => x.LastName, x => x.FirstName, x => x.OrganizationName, x => x.OtherLastName, x => x.OtherFirstName)
                    : source.WhereContainsCi(db, token, x => x.LastName, x => x.FirstName, x => x.OrganizationName);
            }
        }

        source = query.IncludeOtherNames
            ? source
                .WhereStartsWithCi(db, query.LastName, x => x.LastName, x => x.OtherLastName)
                .WhereStartsWithCi(db, query.FirstName, x => x.FirstName, x => x.OtherFirstName)
            : source
                .WhereStartsWithCi(db, query.LastName, x => x.LastName)
                .WhereStartsWithCi(db, query.FirstName, x => x.FirstName);

        source = source
            .WhereContainsCi(db, query.OrganizationName, x => x.OrganizationName)
            .WhereStartsWithCi(db, query.AuthorizedOfficialLastName, x => x.AuthorizedOfficialLastName)
            .WhereOrSkip(LocationPredicate(query));

        // Phone: digits only, any of the three phone columns.
        if (NpiNormalization.PhoneDigits(query.Phone) is { } phone)
        {
            source = source.Where(x => x.PracticePhone == phone || x.MailingPhone == phone || x.AuthorizedOfficialPhone == phone);
        }

        source = await WhereTaxonomy(source, query);

        if (!string.IsNullOrWhiteSpace(query.LicenseStateCode))
        {
            var state = query.LicenseStateCode.Trim().ToUpperInvariant();
            var number = string.IsNullOrWhiteSpace(query.LicenseNumber) ? null : query.LicenseNumber.Trim();
            source = number is null
                ? source.Where(x => x.ProviderTaxonomyList.Any(t => t.LicenseStateCode == state))
                : source.Where(x => x.ProviderTaxonomyList.Any(t => t.LicenseStateCode == state && t.LicenseNumber == number));
        }

        source = WhereEnrichment(source, query);
        if (query.PerformsHcpcsFilter is { Count: > 0 } hcpcs)
        {
            var codes = hcpcs.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
            source = source.Where(x => x.TopServiceList.Any(t => codes.Contains(t.HcpcsCode)));
        }

        if (query.PrescribesInPartD == true)
        {
            source = source.Where(x => x.PartDSummary != null);
        }

        if (query.MedicareEnrolled == true)
        {
            source = source.Where(x => x.MedicareEnrollmentList.Any());
        }

        if (query.CanOrderAndRefer == true)
        {
            source = source.Where(x => x.OrderReferring != null
                && (x.OrderReferring.CanOrderPartB || x.OrderReferring.CanOrderDme || x.OrderReferring.CanOrderHomeHealth || x.OrderReferring.CanOrderPowerMobility || x.OrderReferring.CanOrderHospice));
        }

        if (query.MedicareOptedOut == true)
        {
            var start = Today().ToUtcStart();
            var endExclusive = Today().ToUtcEndExclusive();
            source = source.Where(x => x.OptOutList.Any(o => o.OptOutEffectiveDate < endExclusive && (o.OptOutEndDate == null || o.OptOutEndDate >= start)));
        }

        source = query.ExclusionStatus switch
        {
            ExclusionFilterConstants.ExcludedOnly => source.Where(x => x.ExclusionList.Any(e => e.ReinstatementDate == null)),
            ExclusionFilterConstants.NotExcluded => source.Where(x => !x.ExclusionList.Any(e => e.ReinstatementDate == null)),
            _ => source,
        };

        // The columns carry a time component; each "From" is that date's midnight (UTC) and each "To" is
        // exclusive of the next midnight, so a record stamped later on the boundary date is still included.
        return source
            .WhereNotNull(query.EnumerationDateFrom, value => x => x.EnumerationDate >= value.ToUtcStart())
            .WhereNotNull(query.EnumerationDateTo, value => x => x.EnumerationDate < value.ToUtcEndExclusive())
            .WhereNotNull(query.LastUpdateDateFrom, value => x => x.LastUpdateDate >= value.ToUtcStart())
            .WhereNotNull(query.LastUpdateDateTo, value => x => x.LastUpdateDate < value.ToUtcEndExclusive());
    }

    /// <summary>
    /// The CMS clinician filters. Each is an <c>EXISTS</c> on a child table (never a join), so a clinician with several groups is still
    /// one row. A clinician CMS does not know has no row and never matches any of them. <c>OffersTelehealth</c> and
    /// <c>AcceptsMedicareAssignment</c> only filter when <c>true</c>: CMS publishes no "no", so absence is not a match for "false".
    /// </summary>
    private IQueryable<DbEntity.Provider> WhereEnrichment(IQueryable<DbEntity.Provider> source, ProviderListQueryModel query)
    {
        // All the filters on the clinician profile narrow one profile query, used as a single EXISTS.
        var profiles = _context.ProviderClinicianProfile.AsNoTracking()
            .WhereContainsCi(_context.Database, query.MedicalSchool, x => x.MedicalSchool)
            .WhereNotNull(query.GraduationYearFrom, value => c => c.GraduationYear >= value)
            .WhereNotNull(query.GraduationYearTo, value => c => c.GraduationYear <= value);

        var profileFilter = query.GraduationYearFrom is not null || query.GraduationYearTo is not null || !string.IsNullOrWhiteSpace(query.MedicalSchool);
        if (query.OffersTelehealth == true)
        {
            profiles = profiles.Where(c => c.OffersTelehealth == true);
            profileFilter = true;
        }

        if (query.AcceptsMedicareAssignment == true)
        {
            profiles = profiles.Where(c => c.AcceptsMedicareAssignment == MedicareAssignmentConstants.Yes);
            profileFilter = true;
        }

        if (profileFilter)
        {
            source = source.Where(x => profiles.Any(c => c.ProviderId == x.Id));
        }

        if (query.FacilityCcnFilter is { Count: > 0 } ccns)
        {
            var codes = ccns.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
            source = source.Where(x => x.FacilityAffiliationList.Any(a => codes.Contains(a.FacilityCcn)));
        }

        if (!string.IsNullOrWhiteSpace(query.GroupPacId))
        {
            var pac = query.GroupPacId.Trim();
            source = source.Where(x => x.GroupAffiliationList.Any(g => g.GroupPacId == pac));
        }

        return source;
    }

    /// <summary>
    /// State, city and ZIP for the practice address, the mailing address, or either (OR of the two address
    /// predicates). <c>null</c> when none of the three is given.
    /// </summary>
    private Expression<Func<DbEntity.Provider, bool>>? LocationPredicate(ProviderListQueryModel query)
    {
        var db = _context.Database;
        var zip5 = string.IsNullOrWhiteSpace(query.PostalCode) ? null : new string(query.PostalCode.Where(char.IsAsciiDigit).ToArray())[..5];

        Expression<Func<DbEntity.Provider, bool>>? practice = DbExtensions.AnyEqualCiPredicate<DbEntity.Provider>(db, query.StateFilter, x => x.PracticeState)
            .AndAlso(DbExtensions.EqualsCiPredicate<DbEntity.Provider>(db, query.City, x => x.PracticeCity))
            .AndAlso(zip5 is null ? null : (Expression<Func<DbEntity.Provider, bool>>)(x => x.PracticePostalCode5 == zip5));

        Expression<Func<DbEntity.Provider, bool>>? mailing = DbExtensions.AnyEqualCiPredicate<DbEntity.Provider>(db, query.StateFilter, x => x.MailingState)
            .AndAlso(DbExtensions.EqualsCiPredicate<DbEntity.Provider>(db, query.City, x => x.MailingCity))
            .AndAlso(DbExtensions.StartsWithCiPredicate<DbEntity.Provider>(db, zip5, x => x.MailingPostalCode));

        return query.AddressType switch
        {
            ProviderSearchAddressConstants.Mailing => mailing,
            ProviderSearchAddressConstants.Any => practice.OrElse(mailing),
            _ => practice,
        };
    }

    /// <summary>
    /// The taxonomy filters: <c>TaxonomyFilter</c> codes and the <c>Specialty</c> text (resolved to codes). Each
    /// applies on its own, so both given means both must hold. "Any slot" is an <c>EXISTS</c> on the child
    /// table; "primary only" uses the derived <c>PrimaryTaxonomyCode</c> column and never touches it.
    /// </summary>
    private async Task<IQueryable<DbEntity.Provider>> WhereTaxonomy(IQueryable<DbEntity.Provider> source, ProviderListQueryModel query)
    {
        var codes = query.TaxonomyFilter?.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
        if (codes is { Count: > 0 })
        {
            source = WhereAnyTaxonomy(source, codes, query.PrimaryTaxonomyOnly);
        }

        if (!string.IsNullOrWhiteSpace(query.Specialty))
        {
            var resolved = (await _taxonomyService.Resolve(query.Specialty)).Select(x => x.ToUpperInvariant()).ToList();
            source = resolved.Count == 0
                ? source.Where(x => false)
                : WhereAnyTaxonomy(source, resolved, query.PrimaryTaxonomyOnly);
        }

        return source;
    }

    private static IQueryable<DbEntity.Provider> WhereAnyTaxonomy(IQueryable<DbEntity.Provider> source, List<string> codes, bool primaryOnly)
        => primaryOnly
            ? source.Where(x => codes.Contains(x.PrimaryTaxonomyCode!))
            : source.Where(x => x.ProviderTaxonomyList.Any(t => codes.Contains(t.TaxonomyCode)));

    private static List<string>? NormalizedCredentials(List<string>? credentials)
        => credentials?.Select(x => NpiNormalization.CredentialNormalized(x)).Where(x => x is not null).Select(x => x!).Distinct().ToList();

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(ProviderListQueryModel.MaxSearchTokens);
}

internal static class ProviderQueryExtensions
{
    /// <summary>Active: never deactivated, or reactivated after the deactivation.</summary>
    public static IQueryable<DbEntity.Provider> WhereActive(this IQueryable<DbEntity.Provider> source)
        => source.Where(x => x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate);

    public static IQueryable<DbEntity.Provider> WhereStatus(this IQueryable<DbEntity.Provider> source, ProviderStatusFilterConstants status)
        => status switch
        {
            ProviderStatusFilterConstants.Deactivated => source.Where(x => x.DeactivationDate != null && (x.ReactivationDate == null || x.ReactivationDate <= x.DeactivationDate)),
            ProviderStatusFilterConstants.All => source,
            _ => source.WhereActive(),
        };
}
