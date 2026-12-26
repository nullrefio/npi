namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One Medicare fee-for-service enrollment of a provider (CMS Public Provider Enrollment file). A provider can have several (one per
/// enrollment ID, for example in two states). Written only by the <c>CmsPublicEnrollment</c> importer. A provider without a row has
/// <b>no data from this source</b>, which is not the same as "not enrolled".
/// </summary>
public class ProviderMedicareEnrollment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int EnrollmentId = 15;
        public const int ProviderTypeCode = 10;
        public const int ProviderTypeDescription = 100;
        public const int EnrollmentState = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The PECOS enrollment ID, for example <c>I20031110000001</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.EnrollmentId)]
    [Indexed]
    public string EnrollmentId { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.ProviderTypeCode)]
    public string? ProviderTypeCode { get; set; }

    [MaxLength(MaxLengthValues.ProviderTypeDescription)]
    public string? ProviderTypeDescription { get; set; }

    /// <summary>The two letter state of the enrollment.</summary>
    [MaxLength(MaxLengthValues.EnrollmentState)]
    public string? EnrollmentState { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
