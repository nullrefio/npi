namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// Medicare Part D prescribing of a provider for the latest data year (CMS Part D Prescribers: by Provider). 1:1. A suppressed count is
/// <c>null</c>. A provider without a row is not in the file (<b>no data</b>). Written only by the <c>CmsPartDByProvider</c> importer.
/// Deliberately its own table rather than columns of <see cref="ProviderPracticeSummary"/>: one source owns one table set (plan
/// principle 2), so each file can be replaced as a snapshot without touching the other's values or data year.
/// </summary>
public class ProviderPartDSummary : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    [Required]
    public int DataYear { get; set; }

    public int? Claims { get; set; }

    public int? Beneficiaries { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
