using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>A hospital that some of an organization's clinicians are affiliated with (CMS Doctors and Clinicians), linking to <c>/facility/{Ccn}</c>.</summary>
[ReadOnly(true)]
public class OrganizationHospitalModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; } = string.Empty;

    /// <summary>The facility lookup's name; the CCN when the lookup has no row.</summary>
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    public string? State { get; internal set; }

    /// <summary>How many of the organization's clinicians are affiliated with the hospital.</summary>
    [Required]
    public int ClinicianCount { get; internal set; }
}
