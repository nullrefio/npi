namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A ZIP code's coordinates as resolved by the Nullref Geolocation gateway (plan E6.1). A cache, not provider data: joined to
/// <c>Provider.PracticePostalCode5</c> without a foreign key. <see cref="IsResolved"/> false means the gateway had no answer for the ZIP
/// at <see cref="ResolvedTimestamp"/>; it is retried after 90 days, not on every run. Written only by the <c>NullrefGeolocation</c> importer
/// and, for a ZIP typed in a search, by the distance search itself.
/// </summary>
public class ZipGeo : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Zip5 = 5;
        public const int StateCode = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Zip5)]
    [Indexed(isUnique: true)]
    public string Zip5 { get; set; } = string.Empty;

    /// <summary>Degrees north; null when unresolved. Indexed for the bounding-box prefilter of the distance search.</summary>
    [Indexed]
    public double? Latitude { get; set; }

    /// <summary>Degrees east; null when unresolved.</summary>
    [Indexed]
    public double? Longitude { get; set; }

    [MaxLength(MaxLengthValues.StateCode)]
    public string? StateCode { get; set; }

    [Required]
    public DateTime ResolvedTimestamp { get; set; }

    [Required]
    public bool IsResolved { get; set; }
}
