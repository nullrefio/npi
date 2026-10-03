using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;

/// <summary>One NUCC taxonomy code and its names.</summary>
[ReadOnly(true)]
public class TaxonomyListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string Code { get; internal set; } = string.Empty;

    [Sortable]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Grouping)]
    public string? Grouping { get; internal set; }

    [Required]
    [Sortable]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Classification)]
    public string Classification { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Specialization)]
    public string? Specialization { get; internal set; }

    [Required]
    [Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Section)]
    public string? Section { get; internal set; }
}
