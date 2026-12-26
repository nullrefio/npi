namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One row of the CMS Medicare Provider and Supplier Taxonomy Crosswalk: a Medicare specialty code and a NUCC taxonomy code it may be reported as.
/// Uniqueness of (taxonomy, specialty) is kept by the importer's merge, not by an index (the composite index attribute is not unique). A lookup, like <see cref="Taxonomy"/>: no foreign key (a code can name a taxonomy the NUCC file lacks). Many-to-many by nature. Written only by the
/// <c>CmsTaxonomyCrosswalk</c> importer, which replaces the whole table.
/// </summary>
public class MedicareSpecialtyTaxonomy : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int MedicareSpecialtyCode = 4;
        public const int ProviderSupplierTypeDescription = 220;
        public const int TaxonomyCode = 10;
        public const int TaxonomyDescription = 300;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The Medicare specialty code as CMS writes it (two characters, such as <c>01</c> or <c>C5</c>), without the footnote marker the file adds to some codes (<c>A0[7]</c>).</summary>
    [Required]
    [MaxLength(MaxLengthValues.MedicareSpecialtyCode)]
    [Indexed(name: "TaxonomySpecialty", columnIndex: 1)]
    public string MedicareSpecialtyCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.ProviderSupplierTypeDescription)]
    public string ProviderSupplierTypeDescription { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.TaxonomyCode)]
    [Indexed(name: "TaxonomySpecialty", columnIndex: 0)]
    public string TaxonomyCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.TaxonomyDescription)]
    public string TaxonomyDescription { get; set; } = string.Empty;
}
