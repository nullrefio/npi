using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Services;

public interface IStaffingDemandService
{
    /// <summary>Hospitals by the contract labor share of their latest cost report. Reports above the outlier threshold are listed apart, unranked, with a note.</summary>
    [QueryMethod("Hospitals")]
    Task<PaginatedResponseModel<HospitalStaffingModel>> Get(HospitalStaffingQueryModel query);

    /// <summary>Nursing homes by the contract share of nursing hours in the latest Payroll Based Journal quarter, with the four-quarter trend.</summary>
    [QueryMethod("NursingHomes")]
    Task<PaginatedResponseModel<NursingHomeStaffingModel>> Get(NursingHomeStaffingQueryModel query);

    /// <summary>Medians and counts for the country or one state.</summary>
    [QueryMethod("Summary")]
    Task<StaffingSummaryModel> Get(StaffingSummaryQueryModel query);
}

/// <summary>
/// Staffing demand (plan executive release, V5.2): the contract labor share of hospital cost reports and the contract share of nursing home hours, from the CMS files. The
/// wording is CMS's ("contract labor", "contract hours"): a share is a fact about a file, not a judgment of the facility, and billing is not employment. Hospital cost reports
/// are self-reported and unaudited. Results are cached for an hour.
/// </summary>
[ScopedLifetime]
public class StaffingDemandService : ServiceBase, IStaffingDemandService
{
    /// <summary>
    /// A contract labor share above this is listed apart from the ranking, with <see cref="OutlierNote"/>. Set from the real distribution of the 2024 cost report file
    /// (docs/profile-cms-hospital-cost-report.md): of 2,984 latest reports with both figures the median is 3.5%, the 90th percentile 11.7% and the 98th about 25%; 52 reports are above 25%.
    /// They include 34 of the 35 Kaiser Foundation Hospital rows in California and Oregon (26.0% to 43.3%), whose cost reports state salaries and the contracted medical group
    /// differently from other hospitals; the Hawaii row (2.8%) is below. A share above this is unusual for the file, not a finding about the hospital.
    /// </summary>
    public const decimal OutlierShare = 0.25m;

    /// <summary>The share the headline row counts facilities above (20%).</summary>
    public const decimal HeadlineShare = 0.20m;

    /// <summary>The note of an outlier row, in place of a rank.</summary>
    public const string OutlierNote = "Unusual for this file: check the hospital's cost report.";

    /// <summary>Most flagged owners listed on a row.</summary>
    public const int MaxFlaggedOwners = 3;

    /// <summary>A state with fewer facilities of a kind than this has no median for that kind.</summary>
    public const int StateMinimumFacilities = 5;

    internal const string CachePrefix = "staffing:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    public StaffingDemandService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<HospitalStaffingModel>> Get(HospitalStaffingQueryModel query)
    {
        query.Validate();
        var state = query.State?.ToUpperInvariant();
        var key = $"{CachePrefix}hospitals:{state}:{query.Cbsa}:{query.ProviderType}:{query.Outliers}:{query.Search}:{query.Order}:{query.PageNumber}:{query.PageSize}".ToLowerInvariant();
        if (_localCache.TryGet(key, out PaginatedResponseModel<HospitalStaffingModel>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = HospitalRows();
        if (!string.IsNullOrEmpty(state))
            rows = rows.Where(x => x.State == state);

        if (query.ProviderType is { } type)
            rows = rows.Where(x => x.ProviderTypeCode == type);

        if (await AreaCcns(query.Cbsa) is { } ccns)
            rows = rows.Where(x => ccns.Contains(x.Ccn));

        foreach (var token in Tokens(query.Search))
            rows = rows.WhereContainsCi(_context.Database, token, x => x.Name);

        rows = query.Outliers == true ? rows.Where(x => x.ContractLaborShare > OutlierShare) : rows.Where(x => x.ContractLaborShare <= OutlierShare);

        var page = await rows
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();

        var offset = (query.PageNumber - 1) * query.PageSize;
        for (var i = 0; i < page.Items.Count; i++)
        {
            page.Items[i].Rank = page.Items[i].IsOutlier ? null : offset + i + 1;
        }

        var flags = await FlagsByCcn(page.Items.Select(x => x.Ccn).ToList());
        foreach (var item in page.Items)
        {
            if (flags.TryGetValue(item.Ccn, out var f))
            {
                item.PrivateEquity = f.PrivateEquity;
                item.HoldingCompany = f.HoldingCompany;
                item.FlaggedOwners = f.Owners;
            }
        }

        _localCache.GetOrAdd(key, page, CacheTime);
        return page;
    }

    public async Task<PaginatedResponseModel<NursingHomeStaffingModel>> Get(NursingHomeStaffingQueryModel query)
    {
        query.Validate();
        var state = query.State?.ToUpperInvariant();
        var key = $"{CachePrefix}nursinghomes:{state}:{query.Cbsa}:{query.ChainId}:{query.OwnerFlag}:{query.Search}:{query.Order}:{query.PageNumber}:{query.PageSize}".ToLowerInvariant();
        if (_localCache.TryGet(key, out PaginatedResponseModel<NursingHomeStaffingModel>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = NursingHomeRows();
        if (!string.IsNullOrEmpty(state))
            rows = rows.Where(x => x.State == state);

        if (query.ChainId is { } chainId)
            rows = rows.Where(x => x.ChainId == chainId);

        if (await AreaCcns(query.Cbsa) is { } ccns)
            rows = rows.Where(x => ccns.Contains(x.Ccn));

        if (query.OwnerFlag is { } flag)
        {
            var flagged = OwnerFlagCcns(flag);
            rows = rows.Where(x => flagged.Contains(x.Ccn));
        }

        foreach (var token in Tokens(query.Search))
            rows = rows.WhereContainsCi(_context.Database, token, x => x.Name);

        var page = await rows
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel();

        var offset = (query.PageNumber - 1) * query.PageSize;
        for (var i = 0; i < page.Items.Count; i++)
        {
            page.Items[i].Rank = offset + i + 1;
        }

        var pageCcns = page.Items.Select(x => x.Ccn).ToList();
        if (pageCcns.Count > 0)
        {
            var quarters = (await _context.NursingHomeStaffing.AsNoTracking()
                    .Where(s => pageCcns.Contains(s.Ccn))
                    .Select(s => new
                    {
                        s.Ccn,
                        s.Quarter,
                        Contract = s.RnContractHours + s.LpnContractHours + s.AideContractHours,
                        Employee = s.RnEmployeeHours + s.LpnEmployeeHours + s.AideEmployeeHours,
                    })
                    .ToListAsync())
                .Where(x => x.Contract + x.Employee > 0)
                .GroupBy(x => x.Ccn, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Quarter, StringComparer.Ordinal).Take(4).Reverse()
                    .Select(x => new NursingHomeShareQuarterModel { Quarter = x.Quarter, ContractShare = Math.Round(x.Contract / (x.Contract + x.Employee), 4) })
                    .ToList(), StringComparer.OrdinalIgnoreCase);
            var flags = await FlagsByCcn(pageCcns);
            foreach (var item in page.Items)
            {
                item.Trend = quarters.TryGetValue(item.Ccn, out var trend) ? trend : [];
                if (flags.TryGetValue(item.Ccn, out var f))
                {
                    item.PrivateEquity = f.PrivateEquity;
                    item.HoldingCompany = f.HoldingCompany;
                    item.Reit = f.Reit;
                    item.FlaggedOwners = f.Owners;
                }
            }
        }

        _localCache.GetOrAdd(key, page, CacheTime);
        return page;
    }

    public async Task<StaffingSummaryModel> Get(StaffingSummaryQueryModel query)
    {
        query.Validate();
        var state = query.State?.ToUpperInvariant();
        var key = $"{CachePrefix}summary:{state}".ToLowerInvariant();
        if (_localCache.TryGet(key, out StaffingSummaryModel? cached) && cached is not null)
        {
            return cached;
        }

        var hospitalRows = HospitalRows();
        var homeRows = NursingHomeRows();
        if (!string.IsNullOrEmpty(state))
        {
            hospitalRows = hospitalRows.Where(x => x.State == state);
            homeRows = homeRows.Where(x => x.State == state);
        }

        var hospitals = await hospitalRows.Select(x => new { x.State, x.ContractLaborShare, x.ContractLabor, x.FiscalYearEnd }).ToListAsync();
        var homes = await homeRows.Select(x => new { x.State, x.ContractShare, x.TotalNursingTurnover, x.Quarter }).ToListAsync();
        var fileYear = hospitals.Count == 0 ? (int?)null : await _context.HospitalCostReport.AsNoTracking().MaxAsync(x => (int?)x.FileYear);
        var processing = homes.Count == 0 ? null : await _context.NursingHomeProfile.AsNoTracking().MaxAsync(x => x.ProcessingDate);

        var model = new StaffingSummaryModel
        {
            State = state,
            Hospitals = new StaffingHospitalSummaryModel
            {
                ReportCount = hospitals.Count,
                MedianContractLaborShare = hospitals.Select(x => x.ContractLaborShare).Median(),
                AboveTwentyPercentCount = hospitals.Count(x => x.ContractLaborShare > HeadlineShare),
                OutlierCount = hospitals.Count(x => x.ContractLaborShare > OutlierShare),
                TotalContractLabor = hospitals.Sum(x => x.ContractLabor),
                FileYear = fileYear,
                LatestFiscalYearEnd = hospitals.Count == 0 ? null : hospitals.Max(x => x.FiscalYearEnd).ToLocalDate(),
            },
            NursingHomes = new StaffingNursingHomeSummaryModel
            {
                HomeCount = homes.Count,
                MedianContractShare = homes.Select(x => x.ContractShare).Median(),
                AboveTwentyPercentCount = homes.Count(x => x.ContractShare > HeadlineShare),
                MedianTotalNursingTurnover = homes.Where(x => x.TotalNursingTurnover != null).Select(x => x.TotalNursingTurnover!.Value).Median(),
                Quarter = homes.Count == 0 ? null : homes.Max(x => x.Quarter),
                ProcessingDate = processing?.ToLocalDate(),
            },
        };

        if (string.IsNullOrEmpty(state))
        {
            var hospitalByState = hospitals.Where(x => !string.IsNullOrEmpty(x.State)).GroupBy(x => x.State!.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.Select(x => x.ContractLaborShare).ToList());
            var homeByState = homes.Where(x => !string.IsNullOrEmpty(x.State)).GroupBy(x => x.State!.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var code in hospitalByState.Keys.Union(homeByState.Keys).OrderBy(x => x, StringComparer.Ordinal))
            {
                var hospitalShares = hospitalByState.GetValueOrDefault(code) ?? [];
                var stateHomes = homeByState.GetValueOrDefault(code) ?? [];
                model.States.Add(new StaffingStateModel
                {
                    State = code,
                    HospitalCount = hospitalShares.Count,
                    HospitalMedianContractShare = hospitalShares.Count >= StateMinimumFacilities ? hospitalShares.Median() : null,
                    NursingHomeCount = stateHomes.Count,
                    NursingHomeMedianContractShare = stateHomes.Count >= StateMinimumFacilities ? stateHomes.Select(x => x.ContractShare).Median() : null,
                    NursingHomeMedianTurnover = stateHomes.Count >= StateMinimumFacilities ? stateHomes.Where(x => x.TotalNursingTurnover != null).Select(x => x.TotalNursingTurnover!.Value).Median() : null,
                });
            }
        }

        _localCache.GetOrAdd(key, model, CacheTime);
        return model;
    }

    /// <summary>
    /// Each hospital's cost report (the table keeps one row per CCN, the latest the yearly file holds: the same report the facility page shows) that states both salaries and contract labor, with the name, city, state and star rating of the
    /// facility lookup, or the name and state of the enrollment when the lookup has no row.
    /// </summary>
    private IQueryable<HospitalRow> HospitalRows()
        => _context.HospitalCostReport.AsNoTracking()
            .Where(r => r.TotalSalaries != null && r.ContractLaborDirectPatientCare != null && r.TotalSalaries >= 0 && r.ContractLaborDirectPatientCare >= 0 && r.TotalSalaries + r.ContractLaborDirectPatientCare > 0)
            .Select(r => new HospitalRow
            {
                Ccn = r.Ccn,
                Name = _context.Facility.Where(f => f.Ccn == r.Ccn).Select(f => f.Name).FirstOrDefault()
                    ?? _context.FacilityEnrollment.Where(e => e.Ccn == r.Ccn).Select(e => e.OrganizationName).FirstOrDefault(),
                City = _context.Facility.Where(f => f.Ccn == r.Ccn).Select(f => f.City).FirstOrDefault(),
                State = _context.Facility.Where(f => f.Ccn == r.Ccn).Select(f => f.State).FirstOrDefault()
                    ?? _context.FacilityEnrollment.Where(e => e.Ccn == r.Ccn).Select(e => e.EnrollmentState).FirstOrDefault(),
                ProviderTypeCode = r.ProviderTypeCode,
                TypeOfControlCode = r.TypeOfControlCode,
                FiscalYearEnd = r.FiscalYearEnd,
                Beds = r.Beds,
                FteEmployees = r.FteEmployees,
                InternResidentFte = r.InternResidentFte,
                TotalSalaries = r.TotalSalaries,
                ContractLabor = r.ContractLaborDirectPatientCare!.Value,
                ContractLaborShare = (decimal)r.ContractLaborDirectPatientCare!.Value / ((decimal)r.TotalSalaries!.Value + (decimal)r.ContractLaborDirectPatientCare!.Value),
                StarRating = _context.Facility.Where(f => f.Ccn == r.Ccn).Select(f => f.OverallStarRating).FirstOrDefault(),
            });

    /// <summary>The nursing homes with hours in the latest quarter of the file, with their Care Compare row; name and state come from the enrollment.</summary>
    private IQueryable<NursingHomeRow> NursingHomeRows()
    {
        return
            from s in _context.NursingHomeStaffing.AsNoTracking()
            where s.Quarter == _context.NursingHomeStaffing.Max(x => x.Quarter)
            let contract = s.RnContractHours + s.LpnContractHours + s.AideContractHours
            let employee = s.RnEmployeeHours + s.LpnEmployeeHours + s.AideEmployeeHours
            where contract + employee > 0
            join p in _context.NursingHomeProfile.AsNoTracking() on s.Ccn equals p.Ccn into profiles
            from p in profiles.DefaultIfEmpty()
            select new NursingHomeRow
            {
                Ccn = s.Ccn,
                Name = _context.FacilityEnrollment.Where(e => e.Ccn == s.Ccn).Select(e => e.OrganizationName).FirstOrDefault()
                    ?? _context.Facility.Where(f => f.Ccn == s.Ccn).Select(f => f.Name).FirstOrDefault(),
                State = _context.FacilityEnrollment.Where(e => e.Ccn == s.Ccn).Select(e => e.EnrollmentState).FirstOrDefault()
                    ?? _context.Facility.Where(f => f.Ccn == s.Ccn).Select(f => f.State).FirstOrDefault(),
                CertifiedBeds = p.CertifiedBeds,
                ChainId = p.ChainId,
                ChainName = p.ChainName,
                ChainFacilityCount = p.ChainFacilityCount,
                StaffingRating = p.StaffingRating,
                TotalNursingTurnover = p.TotalNursingTurnover,
                AdministratorsLeft = p.AdministratorsLeft,
                Quarter = s.Quarter,
                ContractHours = contract,
                EmployeeHours = employee,
                ContractShare = contract / (contract + employee),
            };
    }

    /// <summary>The CCNs of the facility lookup and of the enrollments (through the provider's practice ZIP code) in the CBSA; null when no CBSA is asked for, empty for an unknown one.</summary>
    private async Task<List<string>?> AreaCcns(string? cbsa)
    {
        if (string.IsNullOrEmpty(cbsa))
            return null;

        var counties = _context.CountyCbsa.AsNoTracking().Where(x => x.CbsaCode == cbsa).Select(x => x.CountyFips);
        var zips = await _context.ZipCounty.AsNoTracking().Where(x => counties.Contains(x.CountyFips)).Select(x => x.Zip5).Distinct().ToListAsync();
        if (zips.Count == 0)
            return [];

        var facilities = await _context.Facility.AsNoTracking().Where(f => f.PostalCode != null && zips.Contains(f.PostalCode.Substring(0, 5))).Select(f => f.Ccn).ToListAsync();
        var enrolled = await (
            from e in _context.FacilityEnrollment.AsNoTracking()
            where e.Ccn != null && e.Npi != null
            join p in _context.Provider.AsNoTracking() on e.Npi equals p.Npi
            where p.PracticePostalCode5 != null && zips.Contains(p.PracticePostalCode5)
            select e.Ccn!).ToListAsync();
        return facilities.Concat(enrolled).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The CCNs whose enrollment lists an organization owner CMS marks yes for the flag.</summary>
    private IQueryable<string> OwnerFlagCcns(OwnershipFlagConstants flag)
    {
        var owners = _context.FacilityOwner.AsNoTracking().Where(o => o.OwnerType == OwnerTypeConstants.Organization);
        owners = flag switch
        {
            OwnershipFlagConstants.PrivateEquity => owners.Where(o => o.IsPrivateEquity == true),
            OwnershipFlagConstants.HoldingCompany => owners.Where(o => o.IsHoldingCompany == true),
            _ => owners.Where(o => o.IsReit == true),
        };
        return from o in owners
               join e in _context.FacilityEnrollment.AsNoTracking() on o.EnrollmentId equals e.EnrollmentId
               where e.Ccn != null
               select e.Ccn!;
    }

    /// <summary>
    /// Per CCN, what the organization owners on its enrollments say for each flag: true if any says yes, false if some answered and none says yes, null if none answered; and the owners
    /// marked yes for private equity, holding company or REIT (at most <see cref="MaxFlaggedOwners"/>, by name).
    /// </summary>
    private async Task<Dictionary<string, CcnFlags>> FlagsByCcn(List<string> ccns)
    {
        var result = new Dictionary<string, CcnFlags>(StringComparer.OrdinalIgnoreCase);
        if (ccns.Count == 0)
            return result;

        var enrollments = await _context.FacilityEnrollment.AsNoTracking()
            .Where(e => e.Ccn != null && ccns.Contains(e.Ccn))
            .Select(e => new { e.EnrollmentId, Ccn = e.Ccn! })
            .ToListAsync();
        if (enrollments.Count == 0)
            return result;

        var ids = enrollments.Select(e => e.EnrollmentId).ToList();
        var owners = await _context.FacilityOwner.AsNoTracking()
            .Where(o => o.OwnerType == OwnerTypeConstants.Organization && ids.Contains(o.EnrollmentId))
            .Select(o => new { o.EnrollmentId, o.OwnerPacId, o.OwnerName, o.IsPrivateEquity, o.IsHoldingCompany, o.IsReit })
            .ToListAsync();
        var byEnrollment = owners.ToLookup(o => o.EnrollmentId, StringComparer.OrdinalIgnoreCase);
        foreach (var group in enrollments.GroupBy(e => e.Ccn, StringComparer.OrdinalIgnoreCase))
        {
            var rows = group.SelectMany(e => byEnrollment[e.EnrollmentId]).ToList();
            result[group.Key] = new CcnFlags
            {
                PrivateEquity = rows.Select(x => x.IsPrivateEquity).Published(),
                HoldingCompany = rows.Select(x => x.IsHoldingCompany).Published(),
                Reit = rows.Select(x => x.IsReit).Published(),
                Owners = rows.Where(x => x.IsPrivateEquity == true || x.IsHoldingCompany == true || x.IsReit == true)
                    .GroupBy(x => x.OwnerPacId, StringComparer.Ordinal)
                    .Select(g => new StaffingOwnerModel { OwnerPacId = g.Key, Name = g.Select(x => x.OwnerName).Where(n => !string.IsNullOrWhiteSpace(n)).OrderBy(n => n, StringComparer.Ordinal).FirstOrDefault() })
                    .OrderBy(x => x.Name, StringComparer.Ordinal).ThenBy(x => x.OwnerPacId, StringComparer.Ordinal)
                    .Take(MaxFlaggedOwners)
                    .ToList(),
            };
        }

        return result;
    }

    private sealed class CcnFlags
    {
        public bool? PrivateEquity { get; init; }

        public bool? HoldingCompany { get; init; }

        public bool? Reit { get; init; }

        public List<StaffingOwnerModel> Owners { get; init; } = [];
    }

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
