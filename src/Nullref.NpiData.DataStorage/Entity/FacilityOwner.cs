namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One owner, manager or officer of a facility enrollment, from a CMS All Owners file (the same six facility types as <see cref="FacilityEnrollment"/>).
/// A row names a person or an organization and the role CMS lists them in (a 5% ownership interest, corporate director, operational or managerial
/// control and so on): <b>a role is not always an ownership stake</b>. <b>Owner addresses are never imported</b> (the columns are not mapped), nor the owner's
/// doing-business-as name. Keyed by <see cref="EnrollmentId"/> with no foreign key, so the two imports stay independent; owners are loaded after the
/// enrollments, because the facility type is taken from the enrollment. Uniqueness of (enrollment, owner PAC ID, role) is kept by the importer's merge. Written only by
/// the <c>CmsFacilityOwners</c> importer, which replaces the rows of the facility types the file contains.
/// </summary>
public class FacilityOwner : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int OwnerPacId = 10;
        public const int OwnerName = 150;
        public const int OwnerTitle = 35;
        public const int RoleCode = 2;
        public const int Role = 60;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string EnrollmentId { get; set; } = string.Empty;

    /// <summary>Copied from the enrollment when the row is loaded; the importer replaces owners by facility type.</summary>
    [Required]
    [EnumConstraint(typeof(FacilityTypeConstants))]
    [Indexed]
    public FacilityTypeConstants FacilityType { get; set; } = FacilityTypeConstants.Unknown;

    /// <summary>The owner's PAC ID, ten digits (left-padded). The same PAC on several enrollments is the same owner.</summary>
    [Required]
    [MaxLength(MaxLengthValues.OwnerPacId)]
    [Indexed]
    public string OwnerPacId { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(OwnerTypeConstants))]
    public OwnerTypeConstants OwnerType { get; set; } = OwnerTypeConstants.Unknown;

    /// <summary>
    /// An organization's name, or an individual's first, middle and last name as CMS lists them. <b>Null when CMS publishes none</b>: in the skilled nursing file about 9% of the rows
    /// (mostly "administrator, director or person in charge" and indirect owners) carry the owner's PAC ID, role and date but no name.
    /// </summary>
    [MaxLength(MaxLengthValues.OwnerName)]
    public string? OwnerName { get; set; }

    /// <summary>The job title CMS lists (<c>CHIEF FINANCIAL OFFICER</c>), when it does.</summary>
    [MaxLength(MaxLengthValues.OwnerTitle)]
    public string? OwnerTitle { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.RoleCode)]
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>The role text as CMS writes it, for example <c>5% OR GREATER DIRECT OWNERSHIP INTEREST</c> or <c>OPERATIONAL/MANAGERIAL CONTROL</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Role)]
    public string Role { get; set; } = string.Empty;

    /// <summary>0 to 100 with decimals, when CMS states one (about a quarter to two thirds of the rows).</summary>
    public decimal? OwnershipPercent { get; set; }

    public DateTime? AssociationDate { get; set; }

    // The yes/no flags CMS fills for organization owners only: null for a person (not applicable) and when empty. Never "no" by default.
    public bool? IsHoldingCompany { get; set; }

    public bool? IsPrivateEquity { get; set; }

    public bool? IsReit { get; set; }

    public bool? IsForProfit { get; set; }

    public bool? IsNonProfit { get; set; }
}
