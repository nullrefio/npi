namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The supply of one field in one county, computed from our own data (plan executive phase 1, G1): active individual providers whose <b>primary</b> taxonomy is
/// the code, located by practice ZIP through <see cref="ZipCounty"/> (the same rule as <see cref="AreaProviderSupply"/>). Groups, metros and states are sums of
/// county rows. Only raw counts are stored: the five years-since-graduation bands (CMS Doctors and Clinicians covers Medicare billers only, so
/// <see cref="KnownGraduationYearCount"/> says how many have a year), two registration windows and the number who bill Medicare through an organization. No
/// shares, ranks or cut-offs are stored, so a later page can choose its own. A county with no provider in a field has no row (read as zero). Recomputed after
/// the NPPES, Doctors and Clinicians, ZIP-to-county and PPEF loads, never imported; the bands are counted from the compute date.
/// </summary>
public class MarketSupply : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CountyFips = 5;
        public const int TaxonomyCode = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(name: "CodeCounty", columnIndex: 1)]
    [Indexed(name: "County", columnIndex: 0)]
    public string CountyFips { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.TaxonomyCode)]
    [Indexed(name: "CodeCounty", columnIndex: 0)]
    public string TaxonomyCode { get; set; } = string.Empty;

    [Required]
    public int ProviderCount { get; set; }

    /// <summary>Providers with a graduation year between 1900 and the compute year (the sum of the five bands).</summary>
    [Required]
    public int KnownGraduationYearCount { get; set; }

    [Required]
    public int Years0To9 { get; set; }

    [Required]
    public int Years10To19 { get; set; }

    [Required]
    public int Years20To29 { get; set; }

    [Required]
    public int Years30To39 { get; set; }

    [Required]
    public int Years40Plus { get; set; }

    /// <summary>Providers whose NPI was enumerated in the 90 days before the compute date. A new NPI is a new registration, not proof of a new graduate.</summary>
    [Required]
    public int NewNpiLast90Days { get; set; }

    /// <summary>Providers whose NPI was enumerated in the 365 days before the compute date.</summary>
    [Required]
    public int NewNpiLast365Days { get; set; }

    /// <summary>Providers with at least one row in <see cref="ProviderBillingOrganization"/>.</summary>
    [Required]
    public int BillingThroughOrganizationCount { get; set; }

    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
