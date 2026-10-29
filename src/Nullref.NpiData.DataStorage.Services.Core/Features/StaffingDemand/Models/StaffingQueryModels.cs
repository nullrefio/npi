using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;

/// <summary>
/// Hospitals ranked by the contract labor share of their latest cost report (plan executive release, V5.2). The share needs both salaries and contract labor on the report.
/// <see cref="Outliers"/> switches the list to the reports whose share is above <see cref="Services.StaffingDemandService.OutlierShare"/>: those carry a note instead of a rank.
/// The sort is the paging <c>Order</c> (default: share, largest first; <c>ContractLabor</c> sorts by dollars).
/// </summary>
public class HospitalStaffingQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public HospitalStaffingQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>A two-letter state code: the state of the facility lookup, or of the enrollment when the lookup has no row.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; set; }

    /// <summary>A five digit metro or micro area (CBSA) code, matched through the ZIP code of the facility.</summary>
    [AutoTrim]
    [MaxLength(5)]
    public string? Cbsa { get; set; }

    /// <summary>The CMS provider type code of the cost report, for example 1 for general short term hospitals.</summary>
    [Range(1, 99)]
    public int? ProviderType { get; set; }

    /// <summary>True lists only the reports with a share above the outlier threshold (unranked); false or null lists the ranked rest.</summary>
    public bool? Outliers { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        foreach (var result in StaffingRules.ValidatePaging(PageNumber, PageSize, MaxPageSize, Search))
            yield return result;

        foreach (var result in StaffingRules.ValidateArea(State, Cbsa))
            yield return result;
    }
}

/// <summary>
/// Nursing homes by the contract share of nursing hours in the latest Payroll Based Journal quarter (contract hours over employee plus contract hours of RNs, LPNs and
/// aides). The sort is the paging <c>Order</c> (default: contract share, largest first).
/// </summary>
public class NursingHomeStaffingQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public NursingHomeStaffingQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    [AutoTrim]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; set; }

    [AutoTrim]
    [MaxLength(5)]
    public string? Cbsa { get; set; }

    /// <summary>The CMS chain id; only the homes of that chain.</summary>
    [Range(1, int.MaxValue)]
    public int? ChainId { get; set; }

    /// <summary>Only homes with an organization owner CMS marks yes for the flag. Private equity, holding company and REIT are the flags; any other value is rejected.</summary>
    [EnumDataType(typeof(OwnershipFlagConstants))]
    public OwnershipFlagConstants? OwnerFlag { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        foreach (var result in StaffingRules.ValidatePaging(PageNumber, PageSize, MaxPageSize, Search))
            yield return result;

        foreach (var result in StaffingRules.ValidateArea(State, Cbsa))
            yield return result;

        if (OwnerFlag is { } flag && flag is not (OwnershipFlagConstants.PrivateEquity or OwnershipFlagConstants.HoldingCompany or OwnershipFlagConstants.Reit))
            yield return new ValidationResult("OwnerFlag must be PrivateEquity, HoldingCompany or Reit.", [nameof(OwnerFlag)]);
    }
}

/// <summary>The headline figures of the staffing page, for the country or one state.</summary>
public class StaffingSummaryQueryModel : IValidatableObject, IModel
{
    [AutoTrim]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => StaffingRules.ValidateArea(State, null);
}

/// <summary>The checks the staffing query models share.</summary>
internal static class StaffingRules
{
    internal static IEnumerable<ValidationResult> ValidatePaging(int pageNumber, int pageSize, int maxPageSize, string? search)
    {
        if (pageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PagingCriteriaModel.PageNumber)]);

        if (pageSize < 1 || pageSize > maxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {maxPageSize}.", [nameof(PagingCriteriaModel.PageSize)]);

        if (search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(PagingCriteriaModel.Search)]);
    }

    internal static IEnumerable<ValidationResult> ValidateArea(string? state, string? cbsa)
    {
        if (state is { Length: > 0 } && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", ["State"]);

        if (cbsa is { Length: > 0 } && (cbsa.Length != 5 || !cbsa.All(char.IsAsciiDigit)))
            yield return new ValidationResult("Cbsa must be a 5 digit code.", ["Cbsa"]);
    }
}
