using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Utilities;

public static class Extensions
{
    /// <summary>CMS's type of control codes of the cost report file.</summary>
    private static readonly Dictionary<int, string> ControlNames = new()
    {
        [1] = "Voluntary nonprofit, Church",
        [2] = "Voluntary nonprofit, Other",
        [3] = "Proprietary, Individual",
        [4] = "Proprietary, Corporation",
        [5] = "Proprietary, Partnership",
        [6] = "Proprietary, Other",
        [7] = "Governmental, Federal",
        [8] = "Governmental, City-County",
        [9] = "Governmental, County",
        [10] = "Governmental, State",
        [11] = "Governmental, Hospital District",
        [12] = "Governmental, City",
        [13] = "Governmental, Other",
    };

    internal static HospitalStaffingModel ToListModel(this HospitalRow item)
    {
        var outlier = item.ContractLaborShare > StaffingDemandService.OutlierShare;
        return new HospitalStaffingModel
        {
            Ccn = item.Ccn,
            Name = item.Name,
            City = item.City,
            State = item.State,
            ProviderTypeCode = item.ProviderTypeCode,
            TypeOfControl = item.TypeOfControlCode is { } code && ControlNames.TryGetValue(code, out var name) ? name : null,
            FiscalYearEnd = item.FiscalYearEnd.ToLocalDate(),
            Beds = item.Beds,
            FteEmployees = item.FteEmployees,
            InternResidentFte = item.InternResidentFte,
            TotalSalaries = item.TotalSalaries,
            ContractLabor = item.ContractLabor,
            ContractLaborShare = Math.Round(item.ContractLaborShare, 4),
            StarRating = item.StarRating is >= 1 and <= 5 ? item.StarRating : null,
            IsOutlier = outlier,
            Note = outlier ? StaffingDemandService.OutlierNote : null,
        };
    }

    internal static NursingHomeStaffingModel ToListModel(this NursingHomeRow item) => new()
    {
        Ccn = item.Ccn,
        Name = item.Name,
        State = item.State,
        CertifiedBeds = item.CertifiedBeds,
        ChainId = item.ChainId,
        ChainName = item.ChainName,
        ChainFacilityCount = item.ChainFacilityCount,
        StaffingRating = item.StaffingRating is >= 1 and <= 5 ? item.StaffingRating : null,
        TotalNursingTurnover = item.TotalNursingTurnover,
        AdministratorsLeft = item.AdministratorsLeft,
        Quarter = item.Quarter,
        ContractHours = Math.Round(item.ContractHours, 2),
        EmployeeHours = Math.Round(item.EmployeeHours, 2),
        ContractShare = Math.Round(item.ContractShare, 4),
    };

    /// <summary>The median of the values (the mean of the two middle ones for an even count); null for none.</summary>
    internal static decimal? Median(this IEnumerable<decimal> values)
    {
        var sorted = values.OrderBy(x => x).ToList();
        if (sorted.Count == 0)
            return null;

        var mid = sorted.Count / 2;
        var median = sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2m;
        return Math.Round(median, 4);
    }
}
