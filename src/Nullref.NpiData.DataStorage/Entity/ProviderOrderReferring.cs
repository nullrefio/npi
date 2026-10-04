namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// What a provider is eligible to order or refer for Medicare patients (CMS Order and Referring file). One row per provider that is
/// in the file; the file lists only eligible providers, so a provider without a row has <b>no data from this source</b>. Written only
/// by the <c>CmsOrderReferring</c> importer.
/// </summary>
public class ProviderOrderReferring : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    [Required]
    public bool CanOrderPartB { get; set; }

    [Required]
    public bool CanOrderDme { get; set; }

    [Required]
    public bool CanOrderHomeHealth { get; set; }

    [Required]
    public bool CanOrderPowerMobility { get; set; }

    [Required]
    public bool CanOrderHospice { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
