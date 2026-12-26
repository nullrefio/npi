using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

/// <summary>
/// Organization owners of facility enrollments. <see cref="PagingCriteriaModel.Search"/> matches the owner's name (every word). The filters narrow the facilities
/// counted: a flag selects owners CMS marked yes for it (<see cref="OwnershipFlagConstants.NonePublished"/> selects owners CMS marked for none), the type and the
/// state select the facilities. Individual owners are never listed.
/// </summary>
public class OwnerListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public OwnerListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    [EnumDataType(typeof(OwnershipFlagConstants))]
    public OwnershipFlagConstants? Flag { get; set; }

    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants? FacilityType { get; set; }

    /// <summary>A two-letter state code: the state CMS lists on the facility's enrollment.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);

        if (Flag is { } flag && (flag == OwnershipFlagConstants.Unknown || !Enum.IsDefined(flag)))
            yield return new ValidationResult("Flag must be a known ownership flag.", [nameof(Flag)]);

        if (FacilityType is { } type && (type == FacilityTypeConstants.Unknown || !Enum.IsDefined(type)))
            yield return new ValidationResult("FacilityType must be a known facility type.", [nameof(FacilityType)]);

        if (State is { Length: > 0 } state && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", [nameof(State)]);
    }
}
