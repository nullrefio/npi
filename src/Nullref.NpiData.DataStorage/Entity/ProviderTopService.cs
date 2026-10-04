namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One of a provider's ten most frequent Medicare services for the latest data year (CMS Medicare Physician &amp; Other Practitioners: by
/// Provider and Service), ranked by number of services. The importer reduces the file to at most ten per provider before staging.
/// Beneficiaries is null when the code appears at more than one place of service (the counts cannot be added) or CMS suppressed it.
/// Written only by the <c>CmsUtilizationByService</c> importer.
/// </summary>
public class ProviderTopService : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int HcpcsCode = 5;
        public const int Description = 300;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    [Required]
    public int DataYear { get; set; }

    /// <summary>1 to 10, 1 being the most frequent.</summary>
    [Required]
    public int Rank { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.HcpcsCode)]
    [Indexed]
    public string HcpcsCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Description)]
    public string Description { get; set; } = string.Empty;

    public long? Services { get; set; }

    public int? Beneficiaries { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
