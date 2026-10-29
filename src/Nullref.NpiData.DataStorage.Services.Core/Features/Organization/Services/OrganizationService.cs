using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;

public interface IOrganizationService
{
    /// <summary>One organization by NPI: who bills Medicare through it, by specialty, credential, state and ZIP, and the hospitals they are affiliated with. 404 for an individual NPI or an organization nobody bills through.</summary>
    [QueryMethod("Find")]
    Task<OrganizationModel> Get(string npi);

    /// <summary>The clinicians who bill Medicare through the organization, as provider search rows.</summary>
    [QueryMethod("Clinicians")]
    Task<PaginatedResponseModel<ProviderListModel>> Get(string npi, OrganizationCliniciansQueryModel query);

    /// <summary>Organizations ranked by the clinicians who bill Medicare through them.</summary>
    [QueryMethod("Leaderboard")]
    Task<PaginatedResponseModel<OrganizationListModel>> Get(OrganizationLeaderboardQueryModel query);
}

/// <summary>
/// Organization pages (plan executive phase 1, G4), read from <c>provider_billing_organization</c>. <b>Billing is not employment</b>: a clinician is listed
/// because Medicare payments are reassigned to the organization, and clinicians who do not bill Medicare are absent. Only active individual providers count.
/// The roster reuses the provider search (its exclusion flags and address suppression), so a suppressed address never leaks through this slice; the map
/// leaves a suppressed clinician out and removed providers are gone from the table at the next recompute. Detail pages are cached for an hour.
/// </summary>
[ScopedLifetime]
public class OrganizationService : ServiceBase, IOrganizationService
{
    /// <summary>Organizations with at least this many clinicians get a sitemap entry (see the sitemap service).</summary>
    public const int SitemapMinClinicians = 25;

    internal const string NotStatedCredential = "Not stated";
    private const string CachePrefix = "organization:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    private readonly ITaxonomyService _taxonomyService;
    private readonly IProviderService _providerService;

    public OrganizationService(IServiceConfiguration serviceConfiguration, ITaxonomyService taxonomyService, IProviderService providerService)
        : base(serviceConfiguration)
    {
        _taxonomyService = taxonomyService.ThrowIfArgumentNull();
        _providerService = providerService.ThrowIfArgumentNull();
    }

    public async Task<OrganizationModel> Get(string npi)
    {
        npi = NormalizeNpi(npi);
        var key = CachePrefix + npi;
        if (_localCache.TryGet(key, out OrganizationModel? cached) && cached is not null)
        {
            return cached;
        }

        var organization = await FindOrganization(npi);

        // The roster: active individual providers who bill through the organization. Every figure below is a group-by on it, never a loop over clinicians.
        var roster = Roster(organization.Id);
        var count = await roster.CountAsync();
        if (count == 0)
        {
            throw new EntityNotFoundException($"organization:{npi}");
        }

        var names = await _taxonomyService.GetDisplayNames();

        var bySpecialty = await roster.Where(x => x.PrimaryTaxonomyCode != null)
            .GroupBy(x => x.PrimaryTaxonomyCode!)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code)
            .ToListAsync();
        var byCredential = await roster
            .GroupBy(x => x.CredentialNormalized ?? string.Empty)
            .Select(g => new { Label = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Label)
            .Take(OrganizationModel.MaxCredentials + 1)
            .ToListAsync();
        var byState = await roster.Where(x => x.PracticeState != null && x.PracticeState != string.Empty)
            .GroupBy(x => x.PracticeState!)
            .Select(g => new { Code = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code)
            .ToListAsync();
        var byZip = await roster.Where(x => x.PracticePostalCode5 != null && x.PracticePostalCode5 != string.Empty
                && !_context.ProviderDisplaySuppression.Any(s => s.ProviderId == x.Id && s.SuppressPracticeAddress))
            .GroupBy(x => x.PracticePostalCode5!)
            .Select(g => new { Zip = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Zip)
            .ToListAsync();
        var hospitalCounts = await _context.ProviderFacilityAffiliation.AsNoTracking()
            .Where(a => roster.Select(r => r.Id).Contains(a.ProviderId))
            .GroupBy(a => a.FacilityCcn)
            .Select(g => new { Ccn = g.Key, Count = g.Select(a => a.ProviderId).Distinct().Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Ccn)
            .Take(OrganizationModel.MaxHospitals)
            .ToListAsync();
        var computed = await _context.ProviderBillingOrganization.AsNoTracking()
            .Where(b => b.OrganizationProviderId == organization.Id)
            .MaxAsync(b => b.ComputedTimestamp);

        var zips = byZip.Select(x => x.Zip).ToList();
        var geo = (await _context.ZipGeo.AsNoTracking()
            .Where(z => zips.Contains(z.Zip5) && z.IsResolved && z.Latitude != null && z.Longitude != null)
            .Select(z => new { z.Zip5, Latitude = z.Latitude!.Value, Longitude = z.Longitude!.Value })
            .ToListAsync()).ToDictionary(x => x.Zip5, StringComparer.Ordinal);
        var ccns = hospitalCounts.Select(x => x.Ccn).ToList();
        var facilities = (await _context.Facility.AsNoTracking().Where(f => ccns.Contains(f.Ccn)).Select(f => new { f.Ccn, f.Name, f.State }).ToListAsync())
            .ToDictionary(x => x.Ccn, StringComparer.OrdinalIgnoreCase);

        var model = new OrganizationModel
        {
            Npi = organization.Npi,
            Name = string.IsNullOrWhiteSpace(organization.OrganizationName) ? organization.Npi : organization.OrganizationName!,
            AddressLine1 = organization.PracticeAddressLine1,
            City = organization.PracticeCity,
            State = organization.PracticeState,
            PostalCode = organization.PracticePostalCode,
            ClinicianCount = count,
            SpecialtyCount = bySpecialty.Count,
            StateCount = byState.Count,
            Specialties = bySpecialty.Take(OrganizationModel.MaxSpecialties)
                .Select(x => Count(x.Code, names.TryGetValue(x.Code, out var name) ? name : x.Code, x.Count)).ToList(),
            Credentials = byCredential.Take(OrganizationModel.MaxCredentials)
                .Select(x => Count(null, x.Label.Length == 0 ? NotStatedCredential : x.Label, x.Count)).ToList(),
            States = byState.Select(x => Count(x.Code, x.Code, x.Count)).ToList(),
            Zips = byZip.Where(x => geo.ContainsKey(x.Zip)).Take(OrganizationModel.MaxZips)
                .Select(x => new OrganizationZipModel { Zip5 = x.Zip, Latitude = geo[x.Zip].Latitude, Longitude = geo[x.Zip].Longitude, Count = x.Count }).ToList(),
            Hospitals = hospitalCounts.Select(x => new OrganizationHospitalModel
            {
                Ccn = x.Ccn,
                Name = facilities.TryGetValue(x.Ccn, out var facility) ? facility.Name : x.Ccn,
                State = facility?.State,
                ClinicianCount = x.Count,
            }).ToList(),
            Enrollment = await FindEnrollment(organization.Npi),
            ComputedAt = DateTime.SpecifyKind(computed, DateTimeKind.Utc).ToLocalDateTime(),
        };
        _localCache.GetOrAdd(key, model, CacheTime);
        return model;
    }

    public async Task<PaginatedResponseModel<ProviderListModel>> Get(string npi, OrganizationCliniciansQueryModel query)
    {
        npi = NormalizeNpi(npi);
        query.Validate();
        var organization = await FindOrganization(npi);
        if (!await Roster(organization.Id).AnyAsync())
        {
            throw new EntityNotFoundException($"organization:{npi}");
        }

        var search = new ProviderListQueryModel
        {
            ReassignsToNpi = npi,
            EntityTypeFilter = [NpiEntityTypeConstants.Individual],
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
            Search = query.Search,
            Order = query.Order,
        };
        if (!string.IsNullOrEmpty(query.TaxonomyCode))
        {
            search.TaxonomyFilter = [query.TaxonomyCode.ToUpperInvariant()];
            search.PrimaryTaxonomyOnly = true;
        }

        if (!string.IsNullOrEmpty(query.State))
        {
            search.StateFilter = [query.State.ToUpperInvariant()];
        }

        return await _providerService.Get(search);
    }

    public async Task<PaginatedResponseModel<OrganizationListModel>> Get(OrganizationLeaderboardQueryModel query)
    {
        query.Validate();
        var codes = await GroupCodes(query);

        var clinicians = _context.Provider.AsNoTracking()
            .Where(x => x.EntityType == NpiEntityTypeConstants.Individual && (x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate));
        if (!string.IsNullOrEmpty(query.TaxonomyCode))
        {
            var code = query.TaxonomyCode.ToUpperInvariant();
            clinicians = clinicians.Where(x => x.PrimaryTaxonomyCode == code);
        }
        else if (codes is not null)
        {
            clinicians = clinicians.Where(x => codes.Contains(x.PrimaryTaxonomyCode!));
        }

        if (!string.IsNullOrEmpty(query.State))
        {
            var state = query.State.ToUpperInvariant();
            clinicians = clinicians.Where(x => x.PracticeState == state);
        }

        var zips = await AreaZips(query.CbsaCode, query.CountyFips);
        if (zips is not null)
        {
            clinicians = clinicians.Where(x => zips.Contains(x.PracticePostalCode5!));
        }

        var organizations = _context.Provider.AsNoTracking().Where(x => x.EntityType == NpiEntityTypeConstants.Organization);
        foreach (var token in Tokens(query.Search))
        {
            organizations = organizations.WhereContainsCi(_context.Database, token, x => x.OrganizationName, x => x.Npi);
        }

        var ranked = _context.ProviderBillingOrganization.AsNoTracking()
            .Join(clinicians, b => b.ProviderId, c => c.Id, (b, c) => b.OrganizationProviderId)
            .GroupBy(id => id)
            .Select(g => new RankRow { OrganizationId = g.Key, ClinicianCount = g.Count() })
            .Join(organizations, r => r.OrganizationId, o => o.Id, (r, o) => new OrganizationRow
            {
                Npi = o.Npi,
                Name = o.OrganizationName ?? o.Npi,
                City = o.PracticeCity,
                State = o.PracticeState,
                ClinicianCount = r.ClinicianCount,
            });

        var key = $"{CachePrefix}leaderboard:{query.TaxonomyCode}:{query.Group}:{query.State}:{query.CbsaCode}:{query.CountyFips}:{query.Search}:{query.Order}:{query.PageNumber}:{query.PageSize}".ToLowerInvariant();
        if (_localCache.TryGet(key, out PaginatedResponseModel<OrganizationListModel>? cached) && cached is not null)
        {
            return cached;
        }

        var page = await ranked
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();
        _localCache.GetOrAdd(key, page, CacheTime);
        return page;
    }

    /// <summary>
    /// The ZIP codes of a metro area's counties or of one county (through <c>zip_county</c>, the rule the supply tables use), or null when the query names neither. An
    /// unknown area gives an empty list, so the ranking is empty; the market brief answers 404 for it before it asks.
    /// </summary>
    internal async Task<List<string>?> AreaZips(string? cbsaCode, string? countyFips)
    {
        if (!string.IsNullOrEmpty(cbsaCode))
        {
            var counties = await _context.CountyCbsa.AsNoTracking().Where(x => x.CbsaCode == cbsaCode).Select(x => x.CountyFips).ToListAsync();
            return await ZipsOf(counties);
        }

        return string.IsNullOrEmpty(countyFips) ? null : await ZipsOf([countyFips]);
    }

    private async Task<List<string>> ZipsOf(List<string> counties) =>
        await _context.ZipCounty.AsNoTracking().Where(x => counties.Contains(x.CountyFips)).Select(x => x.Zip5).Distinct().ToListAsync();

    /// <summary>The active individual providers who bill Medicare through the organization's provider row.</summary>
    private IQueryable<DbEntity.Provider> Roster(Guid organizationProviderId)
        => _context.Provider.AsNoTracking()
            .Where(p => p.EntityType == NpiEntityTypeConstants.Individual && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate))
            .Where(p => _context.ProviderBillingOrganization.Any(b => b.ProviderId == p.Id && b.OrganizationProviderId == organizationProviderId));

    private async Task<DbEntity.Provider> FindOrganization(string npi)
        => await _context.Provider.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Npi == npi && x.EntityType == NpiEntityTypeConstants.Organization)
            .ThrowIfNotFoundAsync(nameof(_context.Provider));

    private static string NormalizeNpi(string npi)
    {
        npi = (npi ?? string.Empty).Trim();
        if (npi.Length != DbEntity.Provider.MaxLengthValues.Npi || !npi.All(char.IsAsciiDigit))
            throw new RequestValidationException(nameof(npi), "The NPI must be 10 digits.");

        return npi;
    }

    private static OrganizationCountModel Count(string? code, string label, int count)
        => new() { Code = code, Label = label.Length > OrganizationModel.LabelMaxLength ? label[..OrganizationModel.LabelMaxLength] : label, Count = count };

    /// <summary>The taxonomy codes of the query's group (a field from <see cref="TaxonomyGroups"/>), or null when no group is asked for.</summary>
    private async Task<List<string>?> GroupCodes(OrganizationLeaderboardQueryModel query)
    {
        if (string.IsNullOrEmpty(query.Group))
        {
            return null;
        }

        var group = TaxonomyGroups.All.First(x => string.Equals(x, query.Group, StringComparison.OrdinalIgnoreCase));
        var names = await _taxonomyService.GetNames();
        return names.Where(x => string.Equals(TaxonomyGroups.Find(x.Value.Classification, x.Value.Specialization), group, StringComparison.Ordinal))
            .Select(x => x.Key.ToUpperInvariant())
            .ToList();
    }

    /// <summary>The CMS enrollment of the NPI (a facility such as a hospital or nursing home) with its owners, or null. The same shape the facility page shows.</summary>
    private async Task<Facility.Models.FacilityEnrollmentModel?> FindEnrollment(string npi)
    {
        var enrollment = await _context.FacilityEnrollment.AsNoTracking()
            .Where(x => x.Npi == npi)
            .OrderBy(x => x.EnrollmentId)
            .FirstOrDefaultAsync();
        if (enrollment is null)
        {
            return null;
        }

        var owners = await _context.FacilityOwner.AsNoTracking().Where(x => x.EnrollmentId == enrollment.EnrollmentId).ToListAsync();
        var pacs = owners.Select(x => x.OwnerPacId).Distinct().ToList();
        var enrollmentCounts = pacs.Count == 0
            ? new Dictionary<string, int>()
            : (await _context.FacilityOwner.AsNoTracking()
                .Where(x => pacs.Contains(x.OwnerPacId))
                .Select(x => new { x.OwnerPacId, x.EnrollmentId })
                .Distinct()
                .ToListAsync())
                .GroupBy(x => x.OwnerPacId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        return enrollment.ToModel(owners, enrollmentCounts, hasProviderProfile: true);
    }

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
