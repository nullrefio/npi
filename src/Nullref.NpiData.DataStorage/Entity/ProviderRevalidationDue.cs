namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A due date from the CMS Revalidation Due Date List: the date by which one enrollment (<see cref="EnrollmentId"/>) must be revalidated.
/// Only rows that carry a due date are stored (CMS leaves it empty for most enrollments, which says nothing). Dates in the past are kept as
/// published and are not shown as "due" (the file does not say whether the enrollment was revalidated since). Written only by the
/// <c>CmsRevalidationDue</c> importer, which replaces the whole table.
/// </summary>
public class ProviderRevalidationDue : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ProviderEnrollment", columnIndex: 0)]
    public Guid ProviderId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed(name: "ProviderEnrollment", columnIndex: 1)]
    public string EnrollmentId { get; set; } = string.Empty;

    [Required]
    [Indexed]
    public DateTime DueDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
