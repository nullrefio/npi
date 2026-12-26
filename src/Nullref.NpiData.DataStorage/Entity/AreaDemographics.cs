namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// Population and household figures for one place from the US Census American Community Survey 5-year data profile (plan W7.1), one row per
/// county or ZCTA. They describe a place, never a provider. Every figure is nullable: Census marks a value it cannot estimate, or that has no
/// sample, with a negative code, and the importer stores those as null. A ZIP code is not a ZCTA, so a figure shown for a provider's practice ZIP
/// is approximate. Written only by the <c>CensusAcs</c> importer, which replaces the whole table with one survey year (the composite
/// <c>GeographyType + GeographyCode</c> index is not unique: the framework does not honour composite uniqueness, the importer de-duplicates).
/// </summary>
public class AreaDemographics : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int GeographyCode = 10;
        public const int AreaName = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [EnumConstraint(typeof(AreaGeographyConstants))]
    [Indexed(name: "GeographyCode", columnIndex: 0)]
    public AreaGeographyConstants GeographyType { get; set; } = AreaGeographyConstants.County;

    /// <summary>Five digit county FIPS, ZCTA or CBSA code.</summary>
    [Required]
    [MaxLength(MaxLengthValues.GeographyCode)]
    [Indexed(name: "GeographyCode", columnIndex: 1)]
    public string GeographyCode { get; set; } = string.Empty;

    /// <summary>The last year of the 5-year estimate (2023 means 2019 to 2023).</summary>
    [Required]
    public int SurveyYear { get; set; }

    /// <summary>The place name as Census writes it (for example "Fulton County, Georgia").</summary>
    [MaxLength(MaxLengthValues.AreaName)]
    public string? AreaName { get; set; }

    public int? Population { get; set; }

    public decimal? MedianAge { get; set; }

    /// <summary>Percent of the population aged 65 and over (0 to 100).</summary>
    public decimal? Percent65Plus { get; set; }

    /// <summary>Median household income in dollars, adjusted to the survey year.</summary>
    public int? MedianHouseholdIncome { get; set; }

    /// <summary>Percent of the civilian noninstitutionalized population with no health insurance (0 to 100).</summary>
    public decimal? PercentUninsured { get; set; }

    /// <summary>Percent of the civilian noninstitutionalized population with a disability (0 to 100).</summary>
    public decimal? PercentWithDisability { get; set; }

    /// <summary>Percent of people 5 and over who speak a language other than English at home (0 to 100).</summary>
    public decimal? PercentNonEnglishAtHome { get; set; }
}
