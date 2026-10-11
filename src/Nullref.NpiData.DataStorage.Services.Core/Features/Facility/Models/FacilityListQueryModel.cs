using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>
/// Search over the CMS facility lookup. <see cref="PagingCriteriaModel.Search"/> matches the name, city or CCN (every word must match somewhere); the
/// website's facility picker types into it. Empty lists every facility by name.
/// </summary>
public class FacilityListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxFilterItems = 100;

    public FacilityListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>Two-letter state codes.</summary>
    public List<string>? StateFilter { get; set; }

    public List<FacilityTypeConstants>? FacilityTypeFilter { get; set; }

    /// <summary>True lists only facilities whose CCN a 340B covered entity currently lists; false only those none does (plan W8.1). Absent means both.</summary>
    public bool? Is340B { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);

        if (StateFilter is { Count: > MaxFilterItems } || (StateFilter?.Any(x => x is null || x.Trim().Length != 2 || !x.Trim().All(char.IsAsciiLetter)) ?? false))
            yield return new ValidationResult($"Every StateFilter entry must be a 2-letter state code (at most {MaxFilterItems}).", [nameof(StateFilter)]);

        if (FacilityTypeFilter is { Count: > MaxFilterItems })
            yield return new ValidationResult($"FacilityTypeFilter can have at most {MaxFilterItems} entries.", [nameof(FacilityTypeFilter)]);
    }
}
