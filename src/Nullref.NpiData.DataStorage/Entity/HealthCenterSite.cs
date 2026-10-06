namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A HRSA-supported health center service delivery or look-alike site (plan X7.1). A lookup, never linked to a person. Sites whose street address
/// HRSA suppresses keep city and state only. Coordinates are the file's own; a site without them has none (the map does not geocode). Written
/// only by the <c>HrsaHealthCenterSites</c> importer, which replaces the whole table.
/// </summary>
public class HealthCenterSite : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int SiteId = 30;
        public const int Name = 200;
        public const int GranteeName = 200;
        public const int SiteType = 100;
        public const int AddressLine1 = 100;
        public const int City = 40;
        public const int State = 2;
        public const int Zip5 = 5;
        public const int Phone = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.SiteId)]
    [Indexed(isUnique: true)]
    public string SiteId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.GranteeName)]
    public string? GranteeName { get; set; }

    [MaxLength(MaxLengthValues.SiteType)]
    public string? SiteType { get; set; }

    [MaxLength(MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    [Indexed]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.Zip5)]
    [Indexed]
    public string? Zip5 { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>Degrees north, from the file; null when not stated.</summary>
    public double? Latitude { get; set; }

    /// <summary>Degrees east, from the file; null when not stated.</summary>
    public double? Longitude { get; set; }
}
