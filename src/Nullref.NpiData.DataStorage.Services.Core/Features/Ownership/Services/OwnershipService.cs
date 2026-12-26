using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Services;

public interface IOwnershipService
{
    /// <summary>Facility counts by type and by each flag (yes, no, not published), nationally or for one state and facility type.</summary>
    [QueryMethod("Summary")]
    Task<OwnershipSummaryModel> Get(OwnershipSummaryQueryModel query);

    /// <summary>Organization owners CMS lists on facility enrollments, with the number of enrollments. Individual owners are never listed.</summary>
    [QueryMethod("Owners")]
    Task<PaginatedResponseModel<OwnerListModel>> Get(OwnerListQueryModel query);

    /// <summary>One organization owner and every enrollment it is listed on. 404 for an unknown PAC ID and for the PAC ID of a person.</summary>
    [QueryMethod("Owner")]
    Task<OwnerModel> Get(string pacId);
}

/// <summary>
/// The ownership explorer (plan executive phase 1, G5), read from CMS's facility enrollment and All Owners files. <b>Neutral:</b> it counts what CMS published, makes
/// no claim about any one ownership type, and treats "not published" as its own answer, never as "no". Only organization owners get a list or a page; a person is
/// listed on the facility page only. Results are cached for an hour.
/// </summary>
[ScopedLifetime]
public class OwnershipService : ServiceBase, IOwnershipService
{
    internal const string CachePrefix = "ownership:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    /// <summary>The five flags the summary counts, in the order the page shows them.</summary>
    internal static readonly OwnershipFlagConstants[] Flags =
    [
        OwnershipFlagConstants.PrivateEquity, OwnershipFlagConstants.HoldingCompany, OwnershipFlagConstants.Reit, OwnershipFlagConstants.ForProfit, OwnershipFlagConstants.NonProfit,
    ];

    public OwnershipService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<OwnershipSummaryModel> Get(OwnershipSummaryQueryModel query)
    {
        query.Validate();
        var state = query.State?.ToUpperInvariant();
        var key = $"{CachePrefix}summary:{state}:{query.FacilityType}";
        if (_localCache.TryGet(key, out OwnershipSummaryModel? cached) && cached is not null)
        {
            return cached;
        }

        var enrollments = Enrollments(state, query.FacilityType);
        var rows = await enrollments.Select(e => new { e.EnrollmentId, e.FacilityType }).ToListAsync();
        var flags = (await EnrollmentFlagsQuery(enrollments).ToListAsync()).ToDictionary(x => x.EnrollmentId, StringComparer.OrdinalIgnoreCase);

        var model = new OwnershipSummaryModel
        {
            FacilityCount = rows.Count,
            Types = rows.GroupBy(x => x.FacilityType)
                .OrderByDescending(g => g.Count()).ThenBy(g => (int)g.Key)
                .Select(g => new OwnershipTypeCountModel { FacilityType = g.Key, Count = g.Count() })
                .ToList(),
        };
        foreach (var flag in Flags)
        {
            foreach (var type in rows.GroupBy(x => x.FacilityType).OrderBy(g => (int)g.Key))
            {
                var yes = 0;
                var no = 0;
                var notPublished = 0;
                foreach (var row in type)
                {
                    if (!flags.TryGetValue(row.EnrollmentId, out var owners))
                    {
                        notPublished++;
                        continue;
                    }

                    var (isYes, known) = owners.Of(flag);
                    if (isYes)
                        yes++;
                    else if (known)
                        no++;
                    else
                        notPublished++;
                }

                model.Flags.Add(new OwnershipFlagCountModel { Flag = flag, FacilityType = type.Key, Yes = yes, No = no, NotPublished = notPublished });
            }
        }

        _localCache.GetOrAdd(key, model, CacheTime);
        return model;
    }

    public async Task<PaginatedResponseModel<OwnerListModel>> Get(OwnerListQueryModel query)
    {
        query.Validate();
        var state = query.State?.ToUpperInvariant();
        var key = $"{CachePrefix}owners:{query.Flag}:{query.FacilityType}:{state}:{query.Search}:{query.Order}:{query.PageNumber}:{query.PageSize}".ToLowerInvariant();
        if (_localCache.TryGet(key, out PaginatedResponseModel<OwnerListModel>? cached) && cached is not null)
        {
            return cached;
        }

        var owners = OrganizationOwnerRows(state, query.FacilityType);
        foreach (var token in Tokens(query.Search))
        {
            owners = owners.WhereContainsCi(_context.Database, token, x => x.OwnerName);
        }

        var rows = owners
            .GroupBy(o => o.OwnerPacId)
            .Select(g => new OwnerRow
            {
                OwnerPacId = g.Key,
                Name = g.Max(o => o.OwnerName),
                FacilityCount = g.Select(o => o.EnrollmentId).Distinct().Count(),
                IsPrivateEquity = g.Any(o => o.IsPrivateEquity == true),
                IsHoldingCompany = g.Any(o => o.IsHoldingCompany == true),
                IsReit = g.Any(o => o.IsReit == true),
                IsForProfit = g.Any(o => o.IsForProfit == true),
                IsNonProfit = g.Any(o => o.IsNonProfit == true),
                AnyFlagPublished = g.Any(o => o.IsPrivateEquity != null || o.IsHoldingCompany != null || o.IsReit != null || o.IsForProfit != null || o.IsNonProfit != null),
            });
        rows = query.Flag switch
        {
            OwnershipFlagConstants.PrivateEquity => rows.Where(x => x.IsPrivateEquity),
            OwnershipFlagConstants.HoldingCompany => rows.Where(x => x.IsHoldingCompany),
            OwnershipFlagConstants.Reit => rows.Where(x => x.IsReit),
            OwnershipFlagConstants.ForProfit => rows.Where(x => x.IsForProfit),
            OwnershipFlagConstants.NonProfit => rows.Where(x => x.IsNonProfit),
            OwnershipFlagConstants.NonePublished => rows.Where(x => !x.AnyFlagPublished),
            _ => rows,
        };

        var page = await rows
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();

        // Enrich the page in one batch, never per row: the same enrollments by facility type.
        var pacs = page.Items.Select(x => x.OwnerPacId).ToList();
        if (pacs.Count > 0)
        {
            var byType = (await OrganizationOwnerRows(state, query.FacilityType)
                    .Where(o => pacs.Contains(o.OwnerPacId))
                    .Select(o => new { o.OwnerPacId, o.EnrollmentId, o.FacilityType })
                    .Distinct()
                    .ToListAsync())
                .GroupBy(x => x.OwnerPacId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.GroupBy(x => x.FacilityType)
                    .OrderByDescending(t => t.Count()).ThenBy(t => (int)t.Key)
                    .Select(t => new OwnershipTypeCountModel { FacilityType = t.Key, Count = t.Count() })
                    .ToList(), StringComparer.OrdinalIgnoreCase);
            foreach (var item in page.Items)
            {
                item.Types = byType.TryGetValue(item.OwnerPacId, out var types) ? types : [];
            }
        }

        _localCache.GetOrAdd(key, page, CacheTime);
        return page;
    }

    public async Task<OwnerModel> Get(string pacId)
    {
        var pac = NormalizePacId(pacId);
        var key = CachePrefix + "owner:" + pac;
        if (_localCache.TryGet(key, out OwnerModel? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await _context.FacilityOwner.AsNoTracking().Where(x => x.OwnerPacId == pac).ToListAsync();
        if (rows.Count == 0 || rows.Any(x => x.OwnerType != OwnerTypeConstants.Organization))
        {
            // unknown, or a person: there is no page for an individual owner
            throw new EntityNotFoundException($"owner:{pac}");
        }

        var ids = rows.Select(x => x.EnrollmentId).Distinct().ToList();
        var enrollments = (await _context.FacilityEnrollment.AsNoTracking().Where(e => ids.Contains(e.EnrollmentId)).ToListAsync())
            .ToDictionary(e => e.EnrollmentId, StringComparer.OrdinalIgnoreCase);
        var listed = rows
            .Where(r => enrollments.ContainsKey(r.EnrollmentId))
            .Select(r => (Owner: r, Enrollment: enrollments[r.EnrollmentId]))
            .OrderBy(x => x.Enrollment.FacilityType)
            .ThenBy(x => x.Enrollment.EnrollmentState, StringComparer.Ordinal)
            .ThenBy(x => x.Enrollment.OrganizationName, StringComparer.Ordinal)
            .ThenBy(x => x.Owner.RoleCode, StringComparer.Ordinal)
            .ThenBy(x => x.Enrollment.EnrollmentId, StringComparer.Ordinal)
            .ToList();
        if (listed.Count == 0)
        {
            throw new EntityNotFoundException($"owner:{pac}");
        }

        var ccns = listed.Select(x => x.Enrollment.Ccn).Where(x => x != null).Distinct().ToList();
        var points = ccns.Count == 0
            ? []
            : (await (
                from f in _context.Facility.AsNoTracking()
                join z in _context.ZipGeo.AsNoTracking() on f.PostalCode!.Substring(0, 5) equals z.Zip5
                where ccns.Contains(f.Ccn) && z.Latitude != null && z.Longitude != null
                select new { f.Ccn, f.Name, z.Latitude, z.Longitude })
                .ToListAsync())
                .OrderBy(x => x.Ccn, StringComparer.Ordinal)
                .Select(x => new OwnerPointModel { Ccn = x.Ccn, Name = x.Name, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value })
                .ToList();

        var distinct = listed.Select(x => x.Enrollment).DistinctBy(x => x.EnrollmentId).ToList();
        var model = new OwnerModel
        {
            OwnerPacId = pac,
            Name = rows.Select(x => x.OwnerName).Where(x => !string.IsNullOrWhiteSpace(x)).OrderBy(x => x, StringComparer.Ordinal).FirstOrDefault(),
            FacilityCount = distinct.Count,
            FacilitiesTruncated = listed.Count > OwnerModel.MaxFacilities,
            IsPrivateEquity = listed.Select(x => x.Owner.IsPrivateEquity).Published(),
            IsHoldingCompany = listed.Select(x => x.Owner.IsHoldingCompany).Published(),
            IsReit = listed.Select(x => x.Owner.IsReit).Published(),
            IsForProfit = listed.Select(x => x.Owner.IsForProfit).Published(),
            IsNonProfit = listed.Select(x => x.Owner.IsNonProfit).Published(),
            Types = distinct.GroupBy(x => x.FacilityType)
                .OrderByDescending(g => g.Count()).ThenBy(g => (int)g.Key)
                .Select(g => new OwnershipTypeCountModel { FacilityType = g.Key, Count = g.Count() })
                .ToList(),
            States = distinct.Where(x => !string.IsNullOrEmpty(x.EnrollmentState))
                .GroupBy(x => x.EnrollmentState!.ToUpperInvariant())
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new OwnerCountModel { Label = g.Key, Count = g.Count() })
                .ToList(),
            Roles = listed.GroupBy(x => x.Owner.Role)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new OwnerCountModel { Label = g.Key.Length > OwnerModel.LabelMaxLength ? g.Key[..OwnerModel.LabelMaxLength] : g.Key, Count = g.Count() })
                .ToList(),
            Points = points,
            Facilities = listed.Take(OwnerModel.MaxFacilities).Select(x => x.Owner.ToModel(x.Enrollment)).ToList(),
        };
        _localCache.GetOrAdd(key, model, CacheTime);
        return model;
    }

    /// <summary>The enrollments of the state CMS lists on them and of the facility type, when given.</summary>
    private IQueryable<DbEntity.FacilityEnrollment> Enrollments(string? state, FacilityTypeConstants? type)
    {
        var query = _context.FacilityEnrollment.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(state))
        {
            query = query.Where(e => e.EnrollmentState == state);
        }

        if (type is { } facilityType)
        {
            query = query.Where(e => e.FacilityType == facilityType);
        }

        return query;
    }

    /// <summary>Per enrollment: for each flag, whether an organization owner says yes and whether any answered.</summary>
    private IQueryable<EnrollmentFlags> EnrollmentFlagsQuery(IQueryable<DbEntity.FacilityEnrollment> enrollments)
        => _context.FacilityOwner.AsNoTracking()
            .Where(o => o.OwnerType == OwnerTypeConstants.Organization && enrollments.Any(e => e.EnrollmentId == o.EnrollmentId))
            .GroupBy(o => o.EnrollmentId)
            .Select(g => new EnrollmentFlags
            {
                EnrollmentId = g.Key,
                PrivateEquityYes = g.Any(o => o.IsPrivateEquity == true),
                PrivateEquityKnown = g.Any(o => o.IsPrivateEquity != null),
                HoldingCompanyYes = g.Any(o => o.IsHoldingCompany == true),
                HoldingCompanyKnown = g.Any(o => o.IsHoldingCompany != null),
                ReitYes = g.Any(o => o.IsReit == true),
                ReitKnown = g.Any(o => o.IsReit != null),
                ForProfitYes = g.Any(o => o.IsForProfit == true),
                ForProfitKnown = g.Any(o => o.IsForProfit != null),
                NonProfitYes = g.Any(o => o.IsNonProfit == true),
                NonProfitKnown = g.Any(o => o.IsNonProfit != null),
            });

    /// <summary>The organization owner rows on the enrollments of the state and type, with the facility type of the enrollment (the owner file copies it).</summary>
    private IQueryable<DbEntity.FacilityOwner> OrganizationOwnerRows(string? state, FacilityTypeConstants? type)
    {
        var owners = _context.FacilityOwner.AsNoTracking().Where(o => o.OwnerType == OwnerTypeConstants.Organization);
        if (type is { } facilityType)
        {
            owners = owners.Where(o => o.FacilityType == facilityType);
        }

        if (!string.IsNullOrEmpty(state))
        {
            owners = owners.Where(o => _context.FacilityEnrollment.Any(e => e.EnrollmentId == o.EnrollmentId && e.EnrollmentState == state));
        }

        return owners;
    }

    private static string NormalizePacId(string pacId)
    {
        pacId = (pacId ?? string.Empty).Trim();
        if (pacId.Length is 0 or > DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId || !pacId.All(char.IsAsciiDigit))
            throw new RequestValidationException(nameof(pacId), "The PAC ID must be 1 to 10 digits.");

        return pacId.PadLeft(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId, '0');
    }

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
