namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One additional NPI of a Medicare enrollment from the PPEF Additional NPIs file (an enrollment that bills under more than the NPI in the Enrollment file).
/// Keyed by enrollment ID with no foreign key; the NPI may or may not be in the provider table, and some rows name an enrollment that is not in the
/// Enrollment file (counted by the importer, kept). Replaced as a whole by the <c>CmsPpefAdditionalNpi</c> importer.
/// </summary>
public class MedicareAdditionalNpi : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int Npi = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string EnrollmentId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed]
    public string Npi { get; set; } = string.Empty;
}
