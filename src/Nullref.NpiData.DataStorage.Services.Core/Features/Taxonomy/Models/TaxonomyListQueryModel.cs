using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;

/// <summary>
/// Search over the NUCC taxonomy set. <see cref="PagingCriteriaModel.Search"/> matches the code, grouping,
/// classification, specialization and display name (every word must match somewhere). Empty lists everything.
/// </summary>
public class TaxonomyListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public TaxonomyListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary><c>Individual</c> or <c>Non-Individual</c>.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Section)]
    public string? Section { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);
    }
}
