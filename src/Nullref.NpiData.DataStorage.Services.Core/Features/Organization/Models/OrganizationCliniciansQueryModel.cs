using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>
/// The clinicians who bill Medicare through one organization (the NPI is the route value). Paging, search and order are those of the provider search; the
/// two filters narrow the roster by primary specialty and practice state.
/// </summary>
public class OrganizationCliniciansQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public OrganizationCliniciansQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>A NUCC taxonomy code; only clinicians whose primary taxonomy it is.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string? TaxonomyCode { get; set; }

    /// <summary>A two-letter state code of the clinician's practice address.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);

        if (TaxonomyCode is { Length: > 0 } code && (code.Length != DbEntity.Taxonomy.MaxLengthValues.Code || !code.All(char.IsAsciiLetterOrDigit)))
            yield return new ValidationResult("TaxonomyCode must be a 10-character taxonomy code.", [nameof(TaxonomyCode)]);

        if (State is { Length: > 0 } state && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", [nameof(State)]);
    }
}
