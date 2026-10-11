namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A Department of Veterans Affairs health facility (plan W8.2), from the VA Lighthouse Facilities API. A lookup: VA clinicians have no public tie to
/// a facility, so it is never linked to a provider. Coordinates are the API's own. Written only by the <c>VaFacilities</c> importer, which replaces
/// the whole table.
/// </summary>
public class VaFacility : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int VaFacilityId = 20;
        public const int Name = 200;
        public const int Classification = 100;
        public const int AddressLine1 = 100;
        public const int City = 40;
        public const int State = 2;
        public const int Zip5 = 5;
        public const int Phone = 20;
        public const int Services = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The Lighthouse facility id (for example <c>vha_508</c>).</summary>
    [Required]
    [MaxLength(MaxLengthValues.VaFacilityId)]
    [Indexed(isUnique: true)]
    public string VaFacilityId { get; set; } = string.Empty;

    /// <summary>Searched by "contains": a trigram index over <c>name COLLATE "C"</c> is created by <c>Scripts/Always/020_trigram_indexes.sql</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>For example VA Medical Center (VAMC) or Primary Care CBOC.</summary>
    [MaxLength(MaxLengthValues.Classification)]
    public string? Classification { get; set; }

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

    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    /// <summary>The health services the facility lists, as one text (names joined with a semicolon), cut at the column length.</summary>
    [MaxLength(MaxLengthValues.Services)]
    public string? Services { get; set; }
}
