using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;

/// <summary>Filters of the ownership marker layer: facilities with an organization owner CMS marked yes for the flag, and one facility type.</summary>
public class OwnershipMapPointQueryModel : IValidatableObject, IModel
{
    [EnumDataType(typeof(OwnershipFlagConstants))]
    public OwnershipFlagConstants? Flag { get; set; }

    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants? FacilityType { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Flag is { } flag && (flag == OwnershipFlagConstants.Unknown || !Enum.IsDefined(flag)))
            yield return new ValidationResult("Flag must be a known ownership flag.", [nameof(Flag)]);

        if (FacilityType is { } type && (type == FacilityTypeConstants.Unknown || !Enum.IsDefined(type)))
            yield return new ValidationResult("FacilityType must be a known facility type.", [nameof(FacilityType)]);
    }
}
