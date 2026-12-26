namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One non-empty taxonomy slot of a <see cref="Provider"/> (NPPES columns <c>..._1</c> to <c>..._15</c>):
/// a specialty code, optionally the license held for it, and whether it is the primary one.
/// About 11.95 million rows. Written by the importer with <c>COPY</c>, which deletes and re-inserts the
/// slots of every new or changed provider.
/// </summary>
public class ProviderTaxonomy : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TaxonomyCode = 10;
        public const int LicenseNumber = 20;
        public const int LicenseStateCode = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The NPPES slot number, 1 to 15.</summary>
    [Required]
    public int Slot { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.TaxonomyCode)]
    [Indexed]
    public string TaxonomyCode { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.LicenseNumber)]
    [Indexed(name: "License", columnIndex: 1)]
    public string? LicenseNumber { get; set; }

    [MaxLength(MaxLengthValues.LicenseStateCode)]
    [Indexed(name: "License", columnIndex: 0)]
    public string? LicenseStateCode { get; set; }

    [Required]
    public bool IsPrimary { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
