using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>Asks whether an NPI belongs to an active provider with this last name (the "sign up with your NPI" check).</summary>
public class ProviderVerifyModel : IValidatableObject, IModel
{
    [Required]
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string Npi { get; set; } = string.Empty;

    [Required]
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.LastName)]
    public string LastName { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!NpiValidator.IsValid(Npi))
            yield return new ValidationResult("The NPI must be 10 digits with a valid check digit.", [nameof(Npi)]);

        if (string.IsNullOrWhiteSpace(LastName))
            yield return new ValidationResult("The last name is required.", [nameof(LastName)]);
    }
}

/// <summary>
/// The answer to a <see cref="ProviderVerifyModel"/>. A single flag on purpose: a mismatch never says whether
/// the NPI or the name was wrong, and never returns the record.
/// </summary>
[ReadOnly(true)]
public class ProviderVerifyResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool IsMatch { get; internal set; }

    /// <summary>True only when <see cref="IsMatch"/> is true and the NPI has an HHS-OIG exclusion in effect. Always false for a mismatch, so it never reveals anything about an NPI the caller did not name correctly.</summary>
    [Required]
    public bool IsExcluded { get; internal set; }
}
