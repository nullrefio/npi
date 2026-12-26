namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A provider listed in a CMS "Pending Initial Logging and Tracking" file: an initial Medicare enrollment application has been received and is
/// not yet finished. The files carry only the NPI and the name, never a date or a status, so this says "pending as of the last file" and nothing
/// about how long. A provider without a row is not pending, or has no data: the file lists only pending ones. Written only by the two
/// <c>CmsPendingPhysician</c> and <c>CmsPendingNonPhysician</c> importers (one per file, one category each), which replace the rows of their own category.
/// </summary>
public class ProviderMedicarePending : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ProviderCategory", columnIndex: 0)]
    public Guid ProviderId { get; set; }

    [Required]
    [EnumConstraint(typeof(PendingEnrollmentCategoryConstants))]
    [Indexed(name: "ProviderCategory", columnIndex: 1)]
    public PendingEnrollmentCategoryConstants Category { get; set; } = PendingEnrollmentCategoryConstants.Physician;

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
