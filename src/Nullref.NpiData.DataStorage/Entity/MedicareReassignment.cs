namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One Medicare reassignment of benefits from the PPEF Reassignment file: the individual enrollment (<see cref="IndividualEnrollmentId"/>) reassigns its Medicare
/// payments to the receiving enrollment (<see cref="ReceivingEnrollmentId"/>), usually an organization (<c>O...</c>), rarely another individual (about 4,000 of 3.9 million pairs).
/// Keyed by enrollment ID with no foreign key: resolve to providers through <see cref="ProviderMedicareEnrollment.EnrollmentId"/>. Replaced as a whole by the
/// <c>CmsPpefReassignment</c> importer. A reassignment says where a clinician bills, not where they work or who employs them.
/// </summary>
public class MedicareReassignment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string IndividualEnrollmentId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string ReceivingEnrollmentId { get; set; } = string.Empty;
}
