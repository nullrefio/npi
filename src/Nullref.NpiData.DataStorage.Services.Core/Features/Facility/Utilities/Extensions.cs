using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Utilities;

public static class Extensions
{
    public static FacilityListModel ToListModel(this DbEntity.Facility item)
    {
        var model = new FacilityListModel();
        item.CopyTo(model);
        return model;
    }

    public static FacilityModel ToModel(this DbEntity.Facility item, int affiliatedProviderCount)
    {
        var model = new FacilityModel { AffiliatedProviderCount = affiliatedProviderCount };
        item.CopyTo(model);
        return model;
    }

    public static Facility340BModel ToModel(this DbEntity.Facility340BEntity item, DateTime today) =>
        new()
        {
            Entity340BId = item.Entity340BId,
            EntityType = item.EntityType,
            ParticipatingSince = item.ParticipatingSince?.ToLocalDate(),
            TerminatedDate = item.TerminatedDate?.ToLocalDate(),
            IsActive = item.TerminatedDate is null || item.TerminatedDate > today,
            ContractPharmacyCount = item.ContractPharmacyCount,
        };

    /// <summary>
    /// The enrollment with its owners. Owners are ordered so the ownership interests come first, largest percentage first, then by role code and name (a null name last).
    /// <paramref name="enrollmentCounts"/> maps an owner PAC ID to the number of enrollments that list it, this one included.
    /// </summary>
    public static FacilityEnrollmentModel ToModel(this DbEntity.FacilityEnrollment item, IEnumerable<DbEntity.FacilityOwner> owners, IReadOnlyDictionary<string, int> enrollmentCounts, bool hasProviderProfile) =>
        new()
        {
            EnrollmentId = item.EnrollmentId,
            FacilityType = item.FacilityType,
            ProviderType = item.ProviderType,
            Npi = item.Npi,
            HasProviderProfile = hasProviderProfile,
            PacId = item.PacId,
            OrganizationName = item.OrganizationName,
            DoingBusinessAs = item.DoingBusinessAs,
            OrganizationStructure = item.OrganizationStructure,
            EnrollmentState = item.EnrollmentState,
            Owners = owners
                .OrderByDescending(x => x.OwnershipPercent.HasValue)
                .ThenByDescending(x => x.OwnershipPercent)
                .ThenBy(x => x.RoleCode, StringComparer.Ordinal)
                .ThenBy(x => x.OwnerName is null)
                .ThenBy(x => x.OwnerName, StringComparer.Ordinal)
                .ThenBy(x => x.OwnerPacId, StringComparer.Ordinal)
                .Select(x => x.ToModel(enrollmentCounts.TryGetValue(x.OwnerPacId, out var count) ? Math.Max(count - 1, 0) : 0))
                .ToList(),
        };

    public static FacilityCostReportModel ToModel(this DbEntity.HospitalCostReport item)
    {
        decimal? share = null;
        if (item.ContractLaborDirectPatientCare is { } contract && item.TotalSalaries is { } salaries && salaries + contract > 0)
        {
            share = Math.Round((decimal)contract / (salaries + contract), 4);
        }

        return new()
        {
            FileYear = item.FileYear,
            FiscalYearBegin = item.FiscalYearBegin.ToLocalDate(),
            FiscalYearEnd = item.FiscalYearEnd.ToLocalDate(),
            IsRural = item.IsRural,
            Beds = item.Beds,
            FteEmployees = item.FteEmployees,
            InternResidentFte = item.InternResidentFte,
            TotalSalaries = item.TotalSalaries,
            ContractLaborDirectPatientCare = item.ContractLaborDirectPatientCare,
            ContractLaborShare = share,
            TotalPatientRevenue = item.TotalPatientRevenue,
            NetPatientRevenue = item.NetPatientRevenue,
            TotalCosts = item.TotalCosts,
            NetIncome = item.NetIncome,
            UncompensatedCareCost = item.UncompensatedCareCost,
        };
    }

    /// <summary>The nursing home section from either file; <paramref name="profile"/> may be null when only the staffing file lists the CCN. Quarters come oldest first.</summary>
    public static FacilityNursingHomeModel ToModel(this DbEntity.NursingHomeProfile? profile, IEnumerable<DbEntity.NursingHomeStaffing> staffing) =>
        new()
        {
            HasProviderInfo = profile is not null,
            OwnershipType = profile?.OwnershipType,
            CertifiedBeds = profile?.CertifiedBeds,
            ChainId = profile?.ChainId,
            ChainName = profile?.ChainName,
            ChainFacilityCount = profile?.ChainFacilityCount,
            OverallRating = profile?.OverallRating,
            StaffingRating = profile?.StaffingRating,
            TotalNurseHoursPerResidentDay = profile?.TotalNurseHoursPerResidentDay,
            TotalNursingTurnover = profile?.TotalNursingTurnover,
            RnTurnover = profile?.RnTurnover,
            AdministratorsLeft = profile?.AdministratorsLeft,
            ChangedOwnershipLast12Months = profile?.ChangedOwnershipLast12Months,
            ProcessingDate = profile?.ProcessingDate?.ToLocalDate(),
            Staffing = staffing
                .OrderBy(x => x.Quarter, StringComparer.Ordinal)
                .Select(x => new NursingHomeStaffingQuarterModel
                {
                    Quarter = x.Quarter,
                    DaysReported = x.DaysReported,
                    MeanCensus = x.MeanCensus,
                    RnEmployeeHours = x.RnEmployeeHours,
                    RnContractHours = x.RnContractHours,
                    LpnEmployeeHours = x.LpnEmployeeHours,
                    LpnContractHours = x.LpnContractHours,
                    AideEmployeeHours = x.AideEmployeeHours,
                    AideContractHours = x.AideContractHours,
                })
                .ToList(),
        };

    private static FacilityOwnerModel ToModel(this DbEntity.FacilityOwner item, int otherEnrollmentCount) =>
        new()
        {
            OwnerPacId = item.OwnerPacId,
            OwnerType = item.OwnerType,
            OwnerName = item.OwnerName,
            OwnerTitle = item.OwnerTitle,
            RoleCode = item.RoleCode,
            Role = item.Role,
            OwnershipPercent = item.OwnershipPercent,
            AssociationDate = item.AssociationDate?.ToLocalDate(),
            IsHoldingCompany = item.IsHoldingCompany,
            IsPrivateEquity = item.IsPrivateEquity,
            IsReit = item.IsReit,
            IsForProfit = item.IsForProfit,
            IsNonProfit = item.IsNonProfit,
            OtherEnrollmentCount = otherEnrollmentCount,
        };

    private static void CopyTo(this DbEntity.Facility item, FacilityListModel model)
    {
        model.Ccn = item.Ccn;
        model.Name = item.Name;
        model.FacilityType = item.FacilityType;
        model.HospitalType = item.HospitalType;
        model.Ownership = item.Ownership;
        model.AddressLine1 = item.AddressLine1;
        model.City = item.City;
        model.State = item.State;
        model.PostalCode = item.PostalCode;
        model.Phone = item.Phone;
        model.OverallStarRating = item.OverallStarRating;
    }
}
