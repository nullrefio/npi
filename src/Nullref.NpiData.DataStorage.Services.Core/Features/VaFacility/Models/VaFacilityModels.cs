using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Models;

/// <summary>A Department of Veterans Affairs health facility from the VA Lighthouse Facilities API (plan W8.2). Never linked to a provider.</summary>
[ReadOnly(true)]
public class VaFacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.VaFacilityId)]
    public string VaFacilityId { get; internal set; } = string.Empty;

    [Required]
    [Sortable(IsDefault = true)]
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>For example <c>VA Medical Center (VAMC)</c> or <c>Primary Care CBOC</c>, as VA writes it.</summary>
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.Classification)]
    public string? Classification { get; internal set; }

    [MaxLength(DbEntity.VaFacility.MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.VaFacility.MaxLengthValues.Zip5)]
    public string? Zip5 { get; internal set; }

    [MaxLength(DbEntity.VaFacility.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    public double? Latitude { get; internal set; }

    public double? Longitude { get; internal set; }

    /// <summary>The health services the facility lists, names separated by a semicolon.</summary>
    [MaxLength(DbEntity.VaFacility.MaxLengthValues.Services)]
    public string? Services { get; internal set; }
}

/// <summary>Search over the VA health facilities. <see cref="PagingCriteriaModel.Search"/> matches the name, city or id (every word must match somewhere).</summary>
public class VaFacilityListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxFilterItems = 100;

    public VaFacilityListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    /// <summary>Two-letter state codes.</summary>
    public List<string>? StateFilter { get; set; }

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
    }
}
