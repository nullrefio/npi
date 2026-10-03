using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>A hospital or other facility a clinician is affiliated with. The name, city and state come from the facility lookup and are null when the lookup has no row for the CCN.</summary>
[ReadOnly(true)]
public class ProviderFacilityModel : AbstractValidatableModel, IModel
{
    /// <summary>The six character CMS Certification Number; <c>GET api/v1/facility/{ccn}</c> opens it.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderFacilityAffiliation.MaxLengthValues.FacilityCcn)]
    public string FacilityCcn { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    [MaxLength(DbEntity.ProviderFacilityAffiliation.MaxLengthValues.ParentCcn)]
    public string? ParentCcn { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? FacilityName { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    public string? State { get; internal set; }
}
