using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>A practice ZIP of an organization's clinicians with a known center point, for the map. Clinicians whose practice address is suppressed are not counted here.</summary>
[ReadOnly(true)]
public class OrganizationZipModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ZipGeo.MaxLengthValues.Zip5)]
    public string Zip5 { get; internal set; } = string.Empty;

    [Required]
    public double Latitude { get; internal set; }

    [Required]
    public double Longitude { get; internal set; }

    [Required]
    public int Count { get; internal set; }
}
