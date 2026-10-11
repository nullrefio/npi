namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A city (or town) as the NPPES practice addresses name it, with the number of active individual providers there (plan W9). The key of a landing page
/// place: <see cref="CitySlug"/> is unique within a <see cref="State"/>. Two counties each holding a real share of one city name become two pages
/// (<see cref="SplitByCounty"/>, slug suffixed with the county). Computed after every NPPES import, never imported.
/// </summary>
public class LandingCity : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int State = 2;
        public const int CitySlug = 80;
        public const int CityName = 40;
        public const int CountyFips = 5;
        public const int CountyName = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.State)]
    [Indexed(name: "StateSlug", columnIndex: 0)]
    public string State { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.CitySlug)]
    [Indexed(name: "StateSlug", columnIndex: 1)]
    public string CitySlug { get; set; } = string.Empty;

    /// <summary>The city as NPPES writes it (upper case); the value the search filter matches.</summary>
    [Required]
    [MaxLength(MaxLengthValues.CityName)]
    public string CityName { get; set; } = string.Empty;

    /// <summary>The county most of the city's providers practice in (by practice ZIP code), or, on a split page, the county of the page.</summary>
    [MaxLength(MaxLengthValues.CountyFips)]
    public string? CountyFips { get; set; }

    [MaxLength(MaxLengthValues.CountyName)]
    public string? CountyName { get; set; }

    /// <summary>True when this page is one county's share of a city name: the search then also filters by <see cref="CountyFips"/>.</summary>
    [Required]
    public bool SplitByCounty { get; set; }

    /// <summary>Active individual providers whose practice address is in the city (and county, on a split page).</summary>
    [Required]
    public int ProviderCount { get; set; }

    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
