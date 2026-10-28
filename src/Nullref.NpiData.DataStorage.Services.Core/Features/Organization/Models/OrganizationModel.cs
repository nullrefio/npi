using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>
/// An organization that clinicians bill Medicare through (plan executive phase 1, G4). <b>Billing is not employment</b>: the figures come from Medicare
/// reassignments, which say where a clinician sends Medicare payments, not who employs them, and clinicians who do not bill Medicare are not counted.
/// Counts are of active individual providers; a clinician whose practice address is suppressed is counted but not placed on the map.
/// </summary>
[ReadOnly(true)]
public class OrganizationModel : AbstractValidatableModel, IModel
{
    public const int LabelMaxLength = 200;

    /// <summary>The most specialty rows returned (the rest are in <see cref="SpecialtyCount"/>).</summary>
    public const int MaxSpecialties = 30;

    public const int MaxCredentials = 15;
    public const int MaxZips = 2000;
    public const int MaxHospitals = 10;

    [Required]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    /// <summary>The legal business name from NPPES; the NPI when NPPES has none.</summary>
    [Required]
    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeAddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCity)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticePostalCode)]
    public string? PostalCode { get; internal set; }

    /// <summary>Active individual providers who bill Medicare through this organization.</summary>
    [Required]
    public int ClinicianCount { get; internal set; }

    /// <summary>How many different primary specialties those clinicians have.</summary>
    [Required]
    public int SpecialtyCount { get; internal set; }

    [Required]
    public int StateCount { get; internal set; }

    /// <summary>Clinicians by primary specialty, most first, at most <see cref="MaxSpecialties"/> rows; clinicians with no primary taxonomy are in none.</summary>
    [Required]
    public List<OrganizationCountModel> Specialties { get; internal set; } = [];

    /// <summary>Clinicians by credential as NPPES publishes it (normalized), most first; <c>Not stated</c> for none.</summary>
    [Required]
    public List<OrganizationCountModel> Credentials { get; internal set; } = [];

    /// <summary>Clinicians by practice state, most first.</summary>
    [Required]
    public List<OrganizationCountModel> States { get; internal set; } = [];

    /// <summary>Practice ZIPs with a known center point, most clinicians first, at most <see cref="MaxZips"/>.</summary>
    [Required]
    public List<OrganizationZipModel> Zips { get; internal set; } = [];

    /// <summary>The hospitals most of the clinicians are affiliated with, at most <see cref="MaxHospitals"/>.</summary>
    [Required]
    public List<OrganizationHospitalModel> Hospitals { get; internal set; } = [];

    /// <summary>Set when the NPI is also an enrolled facility: its CMS enrollment with the owners CMS lists.</summary>
    public FacilityEnrollmentModel? Enrollment { get; internal set; }

    /// <summary>When the billing organizations were last computed from the Medicare reassignments (UTC).</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ComputedAt { get; internal set; }
}
