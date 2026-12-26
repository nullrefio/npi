using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;

/// <summary>
/// Search over the CMS Medical Equipment Suppliers directory. <see cref="PagingCriteriaModel.Search"/> matches the business name, practice name or city (every
/// word must match somewhere). Empty lists every supplier by name.
/// </summary>
public class MedicalEquipmentSupplierListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxFilterItems = 100;
    public const int MaxCategories = 10;

    public MedicalEquipmentSupplierListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>Two-letter state codes.</summary>
    public List<string>? StateFilter { get; set; }

    /// <summary>A five digit ZIP code of the supplier location.</summary>
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.Zip5)]
    public string? Zip5Filter { get; set; }

    /// <summary>Kinds of equipment or supplies (at most ten, spelled as <c>GET api/v1/equipment-supplier/category</c> lists them). A supplier must carry <b>every</b> one.</summary>
    public List<string>? CategoryFilter { get; set; }

    /// <summary><c>true</c> keeps suppliers the file says accept Medicare assignment. <c>false</c> or unset applies no filter: the file not saying so is not a "no".</summary>
    public bool? AcceptsAssignment { get; set; }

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

        if (Zip5Filter is { Length: > 0 } && (Zip5Filter.Trim().Length != 5 || !Zip5Filter.Trim().All(char.IsAsciiDigit)))
            yield return new ValidationResult("Zip5Filter must be five digits.", [nameof(Zip5Filter)]);

        if (CategoryFilter is { Count: > MaxCategories } || (CategoryFilter?.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > DbEntity.MedicalEquipmentSupplierCategory.MaxLengthValues.Category) ?? false))
            yield return new ValidationResult($"CategoryFilter can have at most {MaxCategories} entries, each up to {DbEntity.MedicalEquipmentSupplierCategory.MaxLengthValues.Category} characters.", [nameof(CategoryFilter)]);
    }
}
