using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;

/// <summary>
/// One hospital's latest cost report (plan executive release, V5.2). <b>Self-reported to CMS and not audited here.</b> Contract labor is a CMS cost-report line (direct patient care)
/// and can include contracted physician groups. Fiscal years differ between hospitals, so two rows do not cover the same months. The ranking is by the column the list is sorted on.
/// A report whose share is above the outlier threshold has no <see cref="Rank"/> and carries <see cref="Note"/>.
/// </summary>
[ReadOnly(true)]
public class HospitalStaffingModel : AbstractValidatableModel, IModel
{
    /// <summary>The position in the sorted, filtered list; null for an outlier.</summary>
    public int? Rank { get; internal set; }

    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.HospitalCostReport.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; } = string.Empty;

    /// <summary>The name in the facility lookup or on the enrollment; null when neither lists the CCN.</summary>
    [Sortable]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? Name { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; internal set; }

    /// <summary>The CMS provider type code of the cost report.</summary>
    public int? ProviderTypeCode { get; internal set; }

    /// <summary>CMS's type of control, for example <c>Voluntary nonprofit, Other</c>; null when the code is not one of CMS's.</summary>
    [MaxLength(60)]
    public string? TypeOfControl { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate FiscalYearEnd { get; internal set; }

    public int? Beds { get; internal set; }

    public decimal? FteEmployees { get; internal set; }

    public decimal? InternResidentFte { get; internal set; }

    /// <summary>Total salaries (adjusted), in dollars.</summary>
    public long? TotalSalaries { get; internal set; }

    /// <summary>Contract labor for direct patient care, in dollars.</summary>
    [Required]
    [Sortable]
    public long ContractLabor { get; internal set; }

    /// <summary>Contract labor over salaries plus contract labor, 0 to 1.</summary>
    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public decimal ContractLaborShare { get; internal set; }

    /// <summary>CMS overall star rating from the facility lookup, 1 to 5.</summary>
    [Range(1, 5)]
    public int? StarRating { get; internal set; }

    /// <summary>True when an organization owner CMS lists on the enrollment is marked private equity; false when some answered and none says yes; null when none answered or no enrollment.</summary>
    public bool? PrivateEquity { get; internal set; }

    public bool? HoldingCompany { get; internal set; }

    /// <summary>The organization owners CMS marks yes for private equity or holding company on the enrollment (at most 3), for the owner pages. Empty when none.</summary>
    [Required]
    public List<StaffingOwnerModel> FlaggedOwners { get; internal set; } = [];

    [Required]
    public bool IsOutlier { get; internal set; }

    /// <summary>For an outlier: the share is unusual for this file and the cost report should be checked; null otherwise.</summary>
    [MaxLength(200)]
    public string? Note { get; internal set; }
}

/// <summary>
/// One nursing home with its Care Compare row and the latest Payroll Based Journal quarter (plan executive release, V5.2). Contract hours are CMS's term. The ranking is by the
/// column the list is sorted on.
/// </summary>
[ReadOnly(true)]
public class NursingHomeStaffingModel : AbstractValidatableModel, IModel
{
    public int? Rank { get; internal set; }

    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.NursingHomeProfile.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; } = string.Empty;

    [Sortable]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.OrganizationName)]
    public string? Name { get; internal set; }

    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; internal set; }

    public int? CertifiedBeds { get; internal set; }

    public int? ChainId { get; internal set; }

    [MaxLength(DbEntity.NursingHomeProfile.MaxLengthValues.ChainName)]
    public string? ChainName { get; internal set; }

    public int? ChainFacilityCount { get; internal set; }

    /// <summary>CMS staffing star rating, 1 to 5.</summary>
    [Range(1, 5)]
    public int? StaffingRating { get; internal set; }

    /// <summary>Total nursing staff turnover, a percentage.</summary>
    [Sortable]
    public decimal? TotalNursingTurnover { get; internal set; }

    public int? AdministratorsLeft { get; internal set; }

    /// <summary>The latest quarter in the loaded file, for example <c>2026Q2</c>; the same for every row.</summary>
    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string Quarter { get; internal set; } = string.Empty;

    /// <summary>Contract hours of RNs, LPNs and aides in the quarter.</summary>
    [Required]
    public decimal ContractHours { get; internal set; }

    /// <summary>Employee hours of RNs, LPNs and aides in the quarter.</summary>
    [Required]
    public decimal EmployeeHours { get; internal set; }

    /// <summary>Contract hours over employee plus contract hours in the latest quarter, 0 to 1.</summary>
    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public decimal ContractShare { get; internal set; }

    /// <summary>The contract share of each stored quarter, oldest first, for the four-quarter trend. Filled after the page is read.</summary>
    [Required]
    public List<NursingHomeShareQuarterModel> Trend { get; internal set; } = [];

    public bool? PrivateEquity { get; internal set; }

    public bool? HoldingCompany { get; internal set; }

    public bool? Reit { get; internal set; }

    /// <summary>The organization owners CMS marks yes for private equity, holding company or REIT on the enrollment (at most 3), for the owner pages. Empty when none.</summary>
    [Required]
    public List<StaffingOwnerModel> FlaggedOwners { get; internal set; } = [];
}

/// <summary>An organization owner CMS lists on a facility's enrollment with a flag marked yes.</summary>
[ReadOnly(true)]
public class StaffingOwnerModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId)]
    public string OwnerPacId { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerName)]
    public string? Name { get; internal set; }
}

/// <summary>The contract share of nursing hours in one quarter.</summary>
[ReadOnly(true)]
public class NursingHomeShareQuarterModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string Quarter { get; internal set; } = string.Empty;

    [Required]
    public decimal ContractShare { get; internal set; }
}

/// <summary>
/// The headline figures of the staffing page for the country or one state, and (for the country) one row per state. Medians and counts describe the facilities CMS files list,
/// not any one facility. Each section names its source and as-of date.
/// </summary>
[ReadOnly(true)]
public class StaffingSummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>The state of the summary; null for the country.</summary>
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; internal set; }

    [Required]
    public StaffingHospitalSummaryModel Hospitals { get; internal set; } = new();

    [Required]
    public StaffingNursingHomeSummaryModel NursingHomes { get; internal set; } = new();

    /// <summary>One row per state with a figure, by state code. Empty when the summary is for one state.</summary>
    [Required]
    public List<StaffingStateModel> States { get; internal set; } = [];
}

[ReadOnly(true)]
public class StaffingHospitalSummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>Cost reports with a contract labor share (both salaries and contract labor stated).</summary>
    [Required]
    public int ReportCount { get; internal set; }

    public decimal? MedianContractLaborShare { get; internal set; }

    /// <summary>Reports with a share above 20% (outliers included).</summary>
    [Required]
    public int AboveTwentyPercentCount { get; internal set; }

    /// <summary>Reports with a share above the outlier threshold, listed unranked.</summary>
    [Required]
    public int OutlierCount { get; internal set; }

    [Required]
    public long TotalContractLabor { get; internal set; }

    /// <summary>The year of the CMS cost-report file; null when none is loaded.</summary>
    public int? FileYear { get; internal set; }

    [LocalDateRange]
    public LocalDate? LatestFiscalYearEnd { get; internal set; }
}

[ReadOnly(true)]
public class StaffingNursingHomeSummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>Homes with hours in the latest quarter.</summary>
    [Required]
    public int HomeCount { get; internal set; }

    public decimal? MedianContractShare { get; internal set; }

    [Required]
    public int AboveTwentyPercentCount { get; internal set; }

    /// <summary>Median total nursing staff turnover (a percentage) over the homes that report it.</summary>
    public decimal? MedianTotalNursingTurnover { get; internal set; }

    /// <summary>The latest quarter in the loaded file; null when none is loaded.</summary>
    [MaxLength(DbEntity.NursingHomeStaffing.MaxLengthValues.Quarter)]
    public string? Quarter { get; internal set; }

    [LocalDateRange]
    public LocalDate? ProcessingDate { get; internal set; }
}

/// <summary>The figures of one state. A state with fewer than <see cref="Services.StaffingDemandService.StateMinimumFacilities"/> facilities leaves the median out.</summary>
[ReadOnly(true)]
public class StaffingStateModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string State { get; internal set; } = string.Empty;

    [Required]
    public int HospitalCount { get; internal set; }

    public decimal? HospitalMedianContractShare { get; internal set; }

    [Required]
    public int NursingHomeCount { get; internal set; }

    public decimal? NursingHomeMedianContractShare { get; internal set; }

    public decimal? NursingHomeMedianTurnover { get; internal set; }
}
