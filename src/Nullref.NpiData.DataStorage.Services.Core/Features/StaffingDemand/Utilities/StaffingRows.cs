using Nullref.EFCore.Extensions;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Utilities;

/// <summary>A hospital's latest cost report as the query projects it; <see cref="Extensions.ToListModel(HospitalRow)"/> maps it. Property names match the sortable model properties.</summary>
internal sealed class HospitalRow : IEntity
{
    public string Ccn { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? City { get; set; }

    public string? State { get; set; }

    public int? ProviderTypeCode { get; set; }

    public int? TypeOfControlCode { get; set; }

    public DateTime FiscalYearEnd { get; set; }

    public int? Beds { get; set; }

    public decimal? FteEmployees { get; set; }

    public decimal? InternResidentFte { get; set; }

    public long? TotalSalaries { get; set; }

    public long ContractLabor { get; set; }

    public decimal ContractLaborShare { get; set; }

    public int? StarRating { get; set; }
}

/// <summary>A nursing home's latest quarter of hours with its Care Compare row; <see cref="Extensions.ToListModel(NursingHomeRow)"/> maps it.</summary>
internal sealed class NursingHomeRow : IEntity
{
    public string Ccn { get; set; } = string.Empty;

    public string? Name { get; set; }

    public string? State { get; set; }

    public int? CertifiedBeds { get; set; }

    public int? ChainId { get; set; }

    public string? ChainName { get; set; }

    public int? ChainFacilityCount { get; set; }

    public int? StaffingRating { get; set; }

    public decimal? TotalNursingTurnover { get; set; }

    public int? AdministratorsLeft { get; set; }

    public string Quarter { get; set; } = string.Empty;

    public decimal ContractHours { get; set; }

    public decimal EmployeeHours { get; set; }

    public decimal ContractShare { get; set; }
}

/// <summary>The few figures the summary needs of one facility.</summary>
internal sealed class ShareRow
{
    public string? State { get; set; }

    public decimal Share { get; set; }

    public decimal? Turnover { get; set; }
}
