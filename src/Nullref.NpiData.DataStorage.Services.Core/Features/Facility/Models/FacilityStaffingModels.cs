using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>
/// One hospital's cost report from the CMS Hospital Provider Cost Report file (plan executive phase 1, G6): the latest fiscal year the yearly file holds for the CCN.
/// <b>Self-reported to CMS and not audited here.</b> Contract labor is a cost-report line (direct patient care) and can include contracted physician groups. Dollar amounts are
/// whole dollars. <c>null</c> on <see cref="FacilityModel.CostReport"/> when no cost report file is loaded or none lists the CCN; a figure CMS leaves empty is <c>null</c>.
/// </summary>
[ReadOnly(true)]
public class FacilityCostReportModel : AbstractValidatableModel, IModel
{
    /// <summary>The year of the CMS file the report came from. It is not the fiscal year (the 2024 file holds fiscal years that end in 2023, 2024 and 2025).</summary>
    [Required]
    public int FileYear { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate FiscalYearBegin { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate FiscalYearEnd { get; internal set; }

    /// <summary>True for a rural hospital, false for an urban one, <c>null</c> when CMS leaves it empty.</summary>
    public bool? IsRural { get; internal set; }

    public int? Beds { get; internal set; }

    /// <summary>Full-time equivalent employees on payroll.</summary>
    public decimal? FteEmployees { get; internal set; }

    /// <summary>Full-time equivalent interns and residents.</summary>
    public decimal? InternResidentFte { get; internal set; }

    /// <summary>Total salaries (adjusted), in dollars.</summary>
    public long? TotalSalaries { get; internal set; }

    /// <summary>Contract labor for direct patient care, in dollars.</summary>
    public long? ContractLaborDirectPatientCare { get; internal set; }

    /// <summary>Contract labor divided by salaries plus contract labor, 0 to 1; <c>null</c> when either figure is missing or the total is not positive.</summary>
    public decimal? ContractLaborShare { get; internal set; }

    public long? TotalPatientRevenue { get; internal set; }

    public long? NetPatientRevenue { get; internal set; }

    public long? TotalCosts { get; internal set; }

    /// <summary>Net income as reported; negative for a loss.</summary>
    public long? NetIncome { get; internal set; }

    public long? UncompensatedCareCost { get; internal set; }
}

/// <summary>
/// What CMS says about a nursing home (plan executive phase 1, G6): the Care Compare provider information row and up to four quarters of Payroll Based Journal nurse staffing.
/// Star ratings are CMS's, hours and turnover are self-reported through payroll. <c>null</c> on <see cref="FacilityModel.NursingHome"/> when neither file lists the CCN.
/// </summary>
[ReadOnly(true)]
public class FacilityNursingHomeModel : AbstractValidatableModel, IModel
{
    /// <summary><c>true</c> when the Care Compare provider information file lists the CCN (the fields below it are then filled as far as CMS fills them).</summary>
    [Required]
    public bool HasProviderInfo { get; internal set; }

    /// <summary>For example <c>For profit - Corporation</c>.</summary>
    [MaxLength(DbEntity.NursingHomeProfile.MaxLengthValues.OwnershipType)]
    public string? OwnershipType { get; internal set; }

    public int? CertifiedBeds { get; internal set; }

    public int? ChainId { get; internal set; }

    [MaxLength(DbEntity.NursingHomeProfile.MaxLengthValues.ChainName)]
    public string? ChainName { get; internal set; }

    /// <summary>How many nursing homes CMS counts in the chain.</summary>
    public int? ChainFacilityCount { get; internal set; }

    /// <summary>CMS overall star rating, 1 to 5; <c>null</c> when CMS does not rate the home.</summary>
    [Range(1, 5)]
    public int? OverallRating { get; internal set; }

    /// <summary>CMS staffing star rating, 1 to 5.</summary>
    [Range(1, 5)]
    public int? StaffingRating { get; internal set; }

    /// <summary>Reported total nurse staffing hours per resident per day.</summary>
    public decimal? TotalNurseHoursPerResidentDay { get; internal set; }

    /// <summary>Total nursing staff turnover, a percentage.</summary>
    public decimal? TotalNursingTurnover { get; internal set; }

    /// <summary>Registered nurse turnover, a percentage.</summary>
    public decimal? RnTurnover { get; internal set; }

    /// <summary>How many administrators have left the home.</summary>
    public int? AdministratorsLeft { get; internal set; }

    /// <summary>True when the home changed ownership in the last 12 months, as of the processing date.</summary>
    public bool? ChangedOwnershipLast12Months { get; internal set; }

    [LocalDateRange]
    public LocalDate? ProcessingDate { get; internal set; }

    /// <summary>The latest four calendar quarters of nurse staffing, oldest first. Empty when the Payroll Based Journal file is not loaded or does not list the CCN.</summary>
    [Required]
    public List<NursingHomeStaffingQuarterModel> Staffing { get; internal set; } = [];
}

/// <summary>One calendar quarter of Payroll Based Journal hours for a nursing home, summed over the days the home reported. Employee and contract hours are separate.</summary>
[ReadOnly(true)]
public class NursingHomeStaffingQuarterModel : AbstractValidatableModel, IModel
{
    /// <summary>For example <c>2026Q2</c>.</summary>
    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string Quarter { get; internal set; } = string.Empty;

    [Required]
    public int DaysReported { get; internal set; }

    /// <summary>The average number of residents on the days reported.</summary>
    [Required]
    public decimal MeanCensus { get; internal set; }

    /// <summary>Registered nurses, including the director of nursing and administrators.</summary>
    [Required]
    public decimal RnEmployeeHours { get; internal set; }

    [Required]
    public decimal RnContractHours { get; internal set; }

    /// <summary>Licensed practical and vocational nurses, including administrators.</summary>
    [Required]
    public decimal LpnEmployeeHours { get; internal set; }

    [Required]
    public decimal LpnContractHours { get; internal set; }

    /// <summary>Certified nurse aides, aide trainees and medication aides.</summary>
    [Required]
    public decimal AideEmployeeHours { get; internal set; }

    [Required]
    public decimal AideContractHours { get; internal set; }
}
