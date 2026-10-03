using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>One taxonomy (specialty) slot of a provider, with its NUCC names when the code is known.</summary>
[ReadOnly(true)]
public class ProviderTaxonomyModel : AbstractValidatableModel, IModel
{
    /// <summary>The NPPES slot, 1 to 15.</summary>
    [Required]
    public int Slot { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.TaxonomyCode)]
    public string TaxonomyCode { get; internal set; } = string.Empty;

    [Required]
    public bool IsPrimary { get; internal set; }

    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseNumber)]
    public string? LicenseNumber { get; internal set; }

    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseStateCode)]
    public string? LicenseStateCode { get; internal set; }

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string? DisplayName { get; internal set; }

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Grouping)]
    public string? Grouping { get; internal set; }

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Classification)]
    public string? Classification { get; internal set; }

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Specialization)]
    public string? Specialization { get; internal set; }
}
