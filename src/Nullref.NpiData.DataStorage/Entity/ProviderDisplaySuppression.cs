namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An operator-entered request to hide a provider's <b>practice</b> or <b>mailing address</b> from display, for a documented
/// safety reason (plan W-D9). 1:1, at most one row per provider. The provider stays findable: NPI, name, licenses and exclusions
/// are untouched, and distance and ZIP search still match the hidden location. Only the address is withheld when a provider is
/// shown. Written only by the importer's <c>suppress</c> command; there is no public endpoint. Not touched by any source import, so it survives re-imports.
/// </summary>
public class ProviderDisplaySuppression : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Reason = 500;
        public const int ReviewedBy = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    [Required]
    public bool SuppressPracticeAddress { get; set; }

    [Required]
    public bool SuppressMailingAddress { get; set; }

    /// <summary>Internal note on why. Never returned by the API.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Reason)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    public DateTime RequestedDate { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.ReviewedBy)]
    public string ReviewedBy { get; set; } = string.Empty;

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
