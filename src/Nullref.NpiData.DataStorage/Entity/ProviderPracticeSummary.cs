namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// Medicare fee-for-service activity of a provider for the latest data year (CMS Medicare Physician &amp; Other Practitioners: by Provider).
/// 1:1. Only the latest year is kept (plan E-D4). CMS suppresses small counts, and a suppressed value is <c>null</c>. A provider without a
/// row has <b>no data from this source</b>. Written only by the <c>CmsUtilizationByProvider</c> importer.
/// </summary>
public class ProviderPracticeSummary : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    [Required]
    public int DataYear { get; set; }

    public int? MedicareBeneficiaries { get; set; }

    public long? MedicareServices { get; set; }

    /// <summary>Whole US dollars (plan E-D8).</summary>
    public long? MedicarePaymentDollars { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
