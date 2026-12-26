namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A Medicare revocation of a provider (CMS Revoked Medicare Providers file), as the file states it: date, reason and the end of the
/// re-enrollment bar when it gives one. Written only by the <c>CmsRevoked</c> importer.
/// </summary>
public class ProviderRevocation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ReasonCode = 20;
        public const int ReasonDescription = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>When the revocation took effect; null when the file gives no date.</summary>
    public DateTime? RevocationDate { get; set; }

    [MaxLength(MaxLengthValues.ReasonCode)]
    public string? ReasonCode { get; set; }

    [MaxLength(MaxLengthValues.ReasonDescription)]
    public string? ReasonDescription { get; set; }

    public DateTime? ReenrollmentBarEndDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
