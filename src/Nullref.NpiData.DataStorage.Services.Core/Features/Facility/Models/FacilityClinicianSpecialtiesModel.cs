using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>A specialty (a NUCC taxonomy code and its name) and how many clinicians affiliated with a facility list it as their primary one.</summary>
[ReadOnly(true)]
public class FacilitySpecialtyCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string TaxonomyCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public int Count { get; internal set; }
}

/// <summary>
/// The specialties of the clinicians affiliated with a facility, from the CMS Doctors and Clinicians facility affiliations. An affiliation is a listing in that file,
/// not employment, and only clinicians who bill Medicare are in it. <see cref="Items"/> are the largest twelve; <see cref="OtherCount"/> is everyone else.
/// </summary>
[ReadOnly(true)]
public class FacilityClinicianSpecialtiesModel : AbstractValidatableModel, IModel
{
    /// <summary>Distinct active individual clinicians with a primary specialty.</summary>
    [Required]
    public int Total { get; internal set; }

    public List<FacilitySpecialtyCountModel> Items { get; internal set; } = [];

    [Required]
    public int OtherCount { get; internal set; }
}
