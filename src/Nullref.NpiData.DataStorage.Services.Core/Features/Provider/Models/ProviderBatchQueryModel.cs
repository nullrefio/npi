using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>Several NPIs in one request, so a caller with a list never makes one request per NPI.</summary>
public class ProviderBatchQueryModel : IValidatableObject, IModel
{
    /// <summary>The most NPIs one request takes.</summary>
    public const int BatchMaxItems = 100;

    [Required]
    public List<string> NpiFilter { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (NpiFilter.Count == 0)
            yield return new ValidationResult("Give at least one NPI.", [nameof(NpiFilter)]);

        if (NpiFilter.Count > BatchMaxItems)
            yield return new ValidationResult($"No more than {BatchMaxItems} NPIs can be requested at once.", [nameof(NpiFilter)]);

        if (NpiFilter.Any(x => !NpiValidator.IsValid(x?.Trim())))
            yield return new ValidationResult("Every NPI must be 10 digits with a valid check digit.", [nameof(NpiFilter)]);
    }
}
