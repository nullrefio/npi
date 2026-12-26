namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The county a ZIP code mostly lies in, from the US Census ZCTA-to-county relationship file (plan E6.0: the geolocation client returns no
/// county). One row per ZIP: the county holding the largest share of the ZCTA's land area. <b>Approximate</b>: a ZIP is not a ZCTA and
/// can cross county lines. Used for county only, never coordinates. Written only by the <c>CensusZctaCounty</c> importer, which is why this
/// is its own table and not columns of <see cref="ZipGeo"/> (one source owns one table set).
/// </summary>
public class ZipCounty : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Zip5 = 5;
        public const int CountyFips = 5;
        public const int CountyName = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Zip5)]
    [Indexed(isUnique: true)]
    public string Zip5 { get; set; } = string.Empty;

    /// <summary>State + county FIPS, five digits.</summary>
    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed]
    public string CountyFips { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.CountyName)]
    public string? CountyName { get; set; }

    /// <summary>Share (0 to 1) of the ZCTA's land area inside this county; below 1 means the ZIP crosses a county line.</summary>
    public double? AreaShare { get; set; }
}
