namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One practice location of a Medicare enrollment from the PPEF Practice Location ("Address Sub-File") file. City, state and five digit ZIP only, as CMS publishes
/// (no street address). One enrollment can have thousands of rows (an organization). Keyed by enrollment ID with no foreign key. Replaced as a whole by the
/// <c>CmsPpefPracticeLocation</c> importer.
/// </summary>
public class MedicareEnrollmentLocation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int City = 40;
        public const int State = 2;
        public const int Zip5 = 5;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string EnrollmentId { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    public string? State { get; set; }

    /// <summary>The first five digits of the ZIP code CMS publishes (nine digits on most rows).</summary>
    [MaxLength(MaxLengthValues.Zip5)]
    [Indexed]
    public string? Zip5 { get; set; }
}
