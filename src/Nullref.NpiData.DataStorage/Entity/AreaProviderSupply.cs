namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// How many active individual providers a county has in a field, computed from our own NPPES data (plan W7.2), and the same count per 100,000
/// residents when the county's population is loaded. Recomputed after every NPPES import, never imported. The county is the county of the
/// provider's <b>practice ZIP</b> (<see cref="ZipCounty"/>), which is approximate, and the count is of NPPES practice addresses, not of people at work. The
/// group is the primary taxonomy's group from <c>TaxonomyGroups</c>. A county with no provider in a group has no row for it (read as zero by the API).
/// </summary>
public class AreaProviderSupply : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CountyFips = 5;
        public const int TaxonomyGroup = 50;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(name: "CountyGroup", columnIndex: 0)]
    public string CountyFips { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.TaxonomyGroup)]
    [Indexed(name: "CountyGroup", columnIndex: 1)]
    public string TaxonomyGroup { get; set; } = string.Empty;

    [Required]
    public int ProviderCount { get; set; }

    /// <summary>Providers per 100,000 residents; null when the county's population is not loaded or is zero.</summary>
    public decimal? Per100k { get; set; }

    /// <summary>The import run (an NPPES, ACS or ZIP-to-county load) that triggered the recompute, when there was one. Not a foreign key: it is a pointer for the reader.</summary>
    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
