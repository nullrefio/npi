namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A hospital or other facility by CCN, from CMS Hospital General Information. A lookup, not a provider: it has no NPI and
/// nothing references it by foreign key (see <see cref="ProviderFacilityAffiliation"/>). Written only by the
/// <c>CmsFacility</c> importer, which replaces the whole table.
/// </summary>
public class Facility : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Ccn = 6;
        public const int Name = 200;
        public const int HospitalType = 100;
        public const int Ownership = 100;
        public const int AddressLine1 = 55;
        public const int City = 40;
        public const int State = 40;
        public const int PostalCode = 20;
        public const int Phone = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed(isUnique: true)]
    public string Ccn { get; set; } = string.Empty;

    /// <summary>Searched by "contains": a trigram index over <c>name COLLATE "C"</c> is created by <c>Scripts/Always/020_trigram_indexes.sql</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(FacilityTypeConstants))]
    [Indexed]
    public FacilityTypeConstants FacilityType { get; set; } = FacilityTypeConstants.Unknown;

    /// <summary>For example Acute Care Hospitals or Critical Access Hospitals.</summary>
    [MaxLength(MaxLengthValues.HospitalType)]
    public string? HospitalType { get; set; }

    [MaxLength(MaxLengthValues.Ownership)]
    public string? Ownership { get; set; }

    [MaxLength(MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    [Indexed]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>The CMS overall star rating (1 to 5). Hospitals only, and only when CMS publishes one.</summary>
    public int? OverallStarRating { get; set; }
}
