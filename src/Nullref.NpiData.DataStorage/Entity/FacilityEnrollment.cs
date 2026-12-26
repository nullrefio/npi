namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One row of a CMS facility enrollment file (hospital, skilled nursing facility, home health agency, hospice, rural health clinic or federally
/// qualified health center): who is enrolled in Medicare under one enrollment ID. A lookup next to <see cref="Facility"/>, not a provider: nothing
/// references it by foreign key. The CCN joins <see cref="Facility"/> (hospitals only for now), the NPI joins the organization's provider record and
/// <see cref="EnrollmentId"/> joins <see cref="FacilityOwner"/>. The facility's address and telephone are not imported (NPPES has them). Written only by the
/// <c>CmsFacilityEnrollment</c> importer, one facility type per file: it replaces the rows of the types the file contains.
/// </summary>
public class FacilityEnrollment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int ProviderType = 60;
        public const int Ccn = 10;
        public const int Npi = 10;
        public const int PacId = 10;
        public const int OrganizationName = 70;
        public const int DoingBusinessAs = 70;
        public const int OrganizationStructure = 15;
        public const int EnrollmentState = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The PECOS enrollment ID (<c>O</c> and 14 digits). Unique across all six facility types.</summary>
    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed(isUnique: true)]
    public string EnrollmentId { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(FacilityTypeConstants))]
    [Indexed]
    public FacilityTypeConstants FacilityType { get; set; } = FacilityTypeConstants.Unknown;

    /// <summary>The provider type text as CMS writes it, for example <c>PART A PROVIDER - CRITICAL ACCESS HOSPITAL</c> (the hospital file mixes three kinds).</summary>
    [MaxLength(MaxLengthValues.ProviderType)]
    public string? ProviderType { get; set; }

    /// <summary>
    /// The CMS Certification Number as published, except that a digits-only value of four or five characters (a lost leading zero) is padded to six. Not always
    /// six characters (a letter suffix, or a nine character value); null on the rare row with none.
    /// </summary>
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed]
    public string? Ccn { get; set; }

    /// <summary>The NPI on the enrollment. Not unique: an NPI can sit on several enrollments.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed]
    public string Npi { get; set; } = string.Empty;

    /// <summary>The organization's PAC ID, ten digits (left-padded; the files drop leading zeros inconsistently).</summary>
    [Required]
    [MaxLength(MaxLengthValues.PacId)]
    [Indexed]
    public string PacId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.OrganizationName)]
    public string OrganizationName { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.DoingBusinessAs)]
    public string? DoingBusinessAs { get; set; }

    /// <summary>Corporation, LLC, partnership, government, other and so on, as CMS writes it.</summary>
    [MaxLength(MaxLengthValues.OrganizationStructure)]
    public string? OrganizationStructure { get; set; }

    [MaxLength(MaxLengthValues.EnrollmentState)]
    public string? EnrollmentState { get; set; }
}
