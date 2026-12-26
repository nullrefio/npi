namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// What the CMS Doctors and Clinicians national file says about one individual: training and Medicare facts. One row per
/// provider that appears in the file (about 2.8 million of the 7.3 million individuals). The file has several rows per
/// clinician (one per group and address), which the importer collapses here. Written only by the <c>CmsClinicians</c>
/// importer, which replaces the whole table on every run. A provider without a row has <b>no data from this source</b>;
/// that is not the same as "no training".
/// </summary>
public class ProviderClinicianProfile : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int PacId = 10;
        public const int MedicalSchool = 100;
        public const int PrimarySpecialty = 100;
        public const int SecondarySpecialties = 400;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    /// <summary>The clinician's PECOS associate ID (<c>Ind_PAC_ID</c>).</summary>
    [Required]
    [MaxLength(MaxLengthValues.PacId)]
    public string PacId { get; set; } = string.Empty;

    /// <summary>The medical school as CMS writes it. <c>OTHER</c> is stored as null.</summary>
    [MaxLength(MaxLengthValues.MedicalSchool)]
    public string? MedicalSchool { get; set; }

    /// <summary>The graduation year; the basis of the "years in practice" filter.</summary>
    [Indexed]
    public int? GraduationYear { get; set; }

    /// <summary>CMS's own specialty text. A different vocabulary from NUCC taxonomy.</summary>
    [MaxLength(MaxLengthValues.PrimarySpecialty)]
    public string? PrimarySpecialty { get; set; }

    /// <summary>The other CMS specialties joined with <c>; </c>. Display only.</summary>
    [MaxLength(MaxLengthValues.SecondarySpecialties)]
    public string? SecondarySpecialties { get; set; }

    public bool? OffersTelehealth { get; set; }

    [Required]
    [EnumConstraint(typeof(MedicareAssignmentConstants))]
    public MedicareAssignmentConstants AcceptsMedicareAssignment { get; set; } = MedicareAssignmentConstants.Unknown;

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
