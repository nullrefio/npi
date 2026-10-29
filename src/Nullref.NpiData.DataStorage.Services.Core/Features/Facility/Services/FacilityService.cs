using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Services;

public interface IFacilityService
{
    /// <summary>Searches the CMS facility lookup by name, city or CCN.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<FacilityListModel>> Get(FacilityListQueryModel query);

    /// <summary>One facility by its six character CCN, with the number of affiliated providers.</summary>
    [QueryMethod("Find")]
    Task<FacilityModel> Get(string ccn);

    /// <summary>The primary specialties of the clinicians affiliated with a facility (CMS Doctors and Clinicians), the largest twelve and the rest together.</summary>
    [QueryMethod("ClinicianSpecialties")]
    Task<FacilityClinicianSpecialtiesModel> GetClinicianSpecialties(string ccn);
}

/// <summary>Read-only access to the facility lookup (hospitals from CMS Hospital General Information).</summary>
[ScopedLifetime]
public class FacilityService : ServiceBase, IFacilityService
{
    public FacilityService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<FacilityListModel>> Get(FacilityListQueryModel query)
    {
        query.Validate();
        var states = query.StateFilter?.Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        var lambda = _context.Facility.AsNoTracking()
            .WhereAnyMatch(query.FacilityTypeFilter, x => x.FacilityType)
            .WhereAnyEqualCi(_context.Database, states, x => x.State);

        if (query.Is340B is { } only)
        {
            var now = _dateService.CurrentDate;
            var active = _context.Facility340BEntity.AsNoTracking().Where(e => e.Ccn != null && (e.TerminatedDate == null || e.TerminatedDate > now)).Select(e => e.Ccn!);
            lambda = only ? lambda.Where(x => active.Contains(x.Ccn)) : lambda.Where(x => !active.Contains(x.Ccn));
        }

        if (query.OwnerPacId?.Trim() is { Length: > 0 } ownerPac)
        {
            var pac = ownerPac.PadLeft(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId, '0');
            var enrollmentIds = _context.FacilityOwner.AsNoTracking().Where(o => o.OwnerPacId == pac).Select(o => o.EnrollmentId);
            var ccns = _context.FacilityEnrollment.AsNoTracking().Where(e => e.Ccn != null && enrollmentIds.Contains(e.EnrollmentId)).Select(e => e.Ccn!);
            lambda = lambda.Where(x => ccns.Contains(x.Ccn));
        }

        foreach (var token in Tokens(query.Search))
        {
            lambda = lambda.WhereContainsCi(_context.Database, token, x => x.Name, x => x.City, x => x.Ccn);
        }

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    internal const int ClinicianSpecialtyCount = 12;

    public async Task<FacilityClinicianSpecialtiesModel> GetClinicianSpecialties(string ccn)
    {
        ccn = (ccn ?? string.Empty).Trim().ToUpperInvariant();
        if (ccn.Length != DbEntity.Facility.MaxLengthValues.Ccn || !ccn.All(char.IsAsciiLetterOrDigit))
            throw new RequestValidationException(nameof(ccn), "The CCN must be 6 letters or digits.");

        var key = $"facility-clinician-specialties:{ccn}";
        if (_localCache.TryGet(key, out FacilityClinicianSpecialtiesModel? cached) && cached is not null)
            return cached;

        // One row per affiliated clinician: active individuals by primary taxonomy. A clinician affiliated twice counts once.
        var rows = await (
            from a in _context.ProviderFacilityAffiliation.AsNoTracking()
            join p in _context.Provider.AsNoTracking() on a.ProviderId equals p.Id
            join t in _context.ProviderTaxonomy.AsNoTracking() on p.Id equals t.ProviderId
            where a.FacilityCcn == ccn && t.IsPrimary
                && p.EntityType == NpiEntityTypeConstants.Individual
                && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate)
            select new { p.Id, t.TaxonomyCode })
            .Distinct()
            .ToListAsync();
        var perCode = rows.GroupBy(x => x.TaxonomyCode).Select(g => new { Code = g.Key, Count = g.Select(x => x.Id).Distinct().Count() })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code, StringComparer.Ordinal).ToList();
        var top = perCode.Take(ClinicianSpecialtyCount).ToList();
        var codes = top.Select(x => x.Code).ToList();
        var names = await _context.Taxonomy.AsNoTracking().Where(x => codes.Contains(x.Code)).Select(x => new { x.Code, x.DisplayName }).ToListAsync();
        var model = new FacilityClinicianSpecialtiesModel
        {
            Total = rows.Select(x => x.Id).Distinct().Count(),
            Items = top.Select(x => new FacilitySpecialtyCountModel
            {
                TaxonomyCode = x.Code,
                Name = names.FirstOrDefault(n => string.Equals(n.Code, x.Code, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? x.Code,
                Count = x.Count,
            }).ToList(),
            OtherCount = perCode.Skip(ClinicianSpecialtyCount).Sum(x => x.Count),
        };
        _localCache.GetOrAdd(key, model, TimeSpan.FromHours(1));
        return model;
    }

    public async Task<FacilityModel> Get(string ccn)
    {
        ccn = (ccn ?? string.Empty).Trim().ToUpperInvariant();
        if (ccn.Length != DbEntity.Facility.MaxLengthValues.Ccn || !ccn.All(char.IsAsciiLetterOrDigit))
            throw new RequestValidationException(nameof(ccn), "The CCN must be 6 letters or digits.");

        var facility = await _context.Facility.AsNoTracking().FirstOrDefaultAsync(x => x.Ccn == ccn);
        if (facility is null)
        {
            // The ownership explorer links every enrolled facility, including types the lookup does not carry; show what the enrollment files say.
            var enrolled = await _context.FacilityEnrollment.AsNoTracking().Where(x => x.Ccn == ccn).OrderBy(x => x.EnrollmentId).FirstOrDefaultAsync()
                ?? throw new EntityNotFoundException(nameof(_context.Facility));
            facility = new DbEntity.Facility
            {
                Ccn = ccn,
                Name = enrolled.OrganizationName,
                FacilityType = enrolled.FacilityType,
                State = enrolled.EnrollmentState,
            };
        }

        var count = await _context.ProviderFacilityAffiliation.AsNoTracking().Where(x => x.FacilityCcn == ccn).Select(x => x.ProviderId).Distinct().CountAsync();
        var model = facility.ToModel(count);
        var today = _dateService.CurrentDate;
        var entity = (await _context.Facility340BEntity.AsNoTracking().Where(x => x.Ccn == ccn).ToListAsync())
            .OrderByDescending(x => x.TerminatedDate == null || x.TerminatedDate > today)
            .ThenByDescending(x => x.ParticipatingSince)
            .ThenBy(x => x.Entity340BId, StringComparer.Ordinal)
            .FirstOrDefault();
        model.Program340B = entity?.ToModel(today);
        model.Enrollment = await FindEnrollment(ccn);
        model.CostReport = (await _context.HospitalCostReport.AsNoTracking().Where(x => x.Ccn == ccn).OrderByDescending(x => x.FiscalYearEnd).FirstOrDefaultAsync())?.ToModel();
        model.NursingHome = await FindNursingHome(ccn);
        return model;
    }

    /// <summary>The Care Compare row and the stored quarters of nurse staffing (at most four, newest four), or null when neither file lists the CCN.</summary>
    private async Task<FacilityNursingHomeModel?> FindNursingHome(string ccn)
    {
        var profile = await _context.NursingHomeProfile.AsNoTracking().FirstOrDefaultAsync(x => x.Ccn == ccn);
        var quarters = (await _context.NursingHomeStaffing.AsNoTracking().Where(x => x.Ccn == ccn).ToListAsync())
            .OrderByDescending(x => x.Quarter, StringComparer.Ordinal)
            .Take(4)
            .ToList();
        return profile is null && quarters.Count == 0 ? null : profile.ToModel(quarters);
    }

    /// <summary>The enrollment CMS lists for the CCN with its owners (most ownership first), or null. Two enrollments never share a CCN in the files; if they did, the lowest enrollment ID wins.</summary>
    private async Task<FacilityEnrollmentModel?> FindEnrollment(string ccn)
    {
        var enrollment = await _context.FacilityEnrollment.AsNoTracking()
            .Where(x => x.Ccn == ccn)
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
        var hasProfile = await _context.Provider.AsNoTracking().AnyAsync(x => x.Npi == enrollment.Npi);
        return enrollment.ToModel(owners, enrollmentCounts, hasProfile);
    }

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
