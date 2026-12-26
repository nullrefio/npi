using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

/// <summary>The ownership summary, nationally or for the enrollment state of one state, optionally for one facility type.</summary>
public class OwnershipSummaryQueryModel : IValidatableObject, IModel
{
    /// <summary>A two-letter state code: the state CMS lists on the facility's enrollment.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; set; }

    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants? FacilityType { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (State is { Length: > 0 } state && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", [nameof(State)]);

        if (FacilityType is { } type && (type == FacilityTypeConstants.Unknown || !Enum.IsDefined(type)))
            yield return new ValidationResult("FacilityType must be a known facility type.", [nameof(FacilityType)]);
    }
}
