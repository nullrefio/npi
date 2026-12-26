namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One group practice a clinician is listed with, and the address CMS lists for it (one row per clinician and group).
/// Written only by the <c>CmsClinicians</c> importer.
/// </summary>
public class ProviderGroupAffiliation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int GroupPacId = 10;
        public const int GroupName = 200;
        public const int AddressLine1 = 55;
        public const int AddressLine2 = 55;
        public const int City = 40;
        public const int State = 40;
        public const int PostalCode = 20;
        public const int Phone = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The group's PECOS associate ID. Lets a profile list the other clinicians in the same group.</summary>
    [MaxLength(MaxLengthValues.GroupPacId)]
    [Indexed]
    public string? GroupPacId { get; set; }

    [MaxLength(MaxLengthValues.GroupName)]
    public string? GroupName { get; set; }

    public int? GroupMemberCount { get; set; }

    [MaxLength(MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.AddressLine2)]
    public string? AddressLine2 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>Group-level Medicare assignment (<c>grp_assgn</c>).</summary>
    [Required]
    [EnumConstraint(typeof(MedicareAssignmentConstants))]
    public MedicareAssignmentConstants AcceptsMedicareAssignment { get; set; } = MedicareAssignmentConstants.Unknown;

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
