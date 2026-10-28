using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>A label and how many of an organization's clinicians have it (a primary specialty, a credential or a practice state).</summary>
[ReadOnly(true)]
public class OrganizationCountModel : AbstractValidatableModel, IModel
{
    /// <summary>The key behind the label: a NUCC taxonomy code for a specialty, a two-letter code for a state; null for a credential.</summary>
    [MaxLength(DbEntity.Provider.MaxLengthValues.PrimaryTaxonomyCode)]
    public string? Code { get; internal set; }

    [Required]
    [MaxLength(OrganizationModel.LabelMaxLength)]
    public string Label { get; internal set; } = string.Empty;

    [Required]
    public int Count { get; internal set; }
}
