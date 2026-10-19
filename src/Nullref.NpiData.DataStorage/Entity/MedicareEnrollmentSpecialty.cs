namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One secondary specialty (provider type) of a Medicare enrollment from the PPEF Secondary Specialty file. The primary type stays on
/// <see cref="ProviderMedicareEnrollment"/>. Keyed by enrollment ID with no foreign key. Replaced as a whole by the <c>CmsPpefSecondarySpecialty</c> importer.
/// </summary>
public class MedicareEnrollmentSpecialty : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int ProviderTypeCode = 10;
        public const int ProviderTypeDescription = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string EnrollmentId { get; set; } = string.Empty;

    /// <summary>The Medicare provider type code, for example <c>14-11</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.ProviderTypeCode)]
    [Indexed]
    public string ProviderTypeCode { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.ProviderTypeDescription)]
    public string? ProviderTypeDescription { get; set; }
}
