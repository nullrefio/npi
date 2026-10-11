namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A 340B Drug Pricing Program covered entity (plan W8.1), from the HRSA OPAIS covered entity export. A lookup, never linked to a person. It links to
/// <see cref="Facility"/> only through the Medicare provider number (a CCN) when the entity lists one; nothing is linked by name. Contract pharmacies
/// are not imported, only their count. Written only by the <c>Hrsa340B</c> importer, which replaces the whole table.
/// </summary>
public class Facility340BEntity : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Entity340BId = 20;
        public const int EntityType = 50;
        public const int Name = 200;
        public const int AddressLine1 = 100;
        public const int City = 40;
        public const int State = 2;
        public const int Zip5 = 5;
        public const int Ccn = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The OPAIS 340B ID (for example <c>DSH110001</c>).</summary>
    [Required]
    [MaxLength(MaxLengthValues.Entity340BId)]
    [Indexed(isUnique: true)]
    public string Entity340BId { get; set; } = string.Empty;

    /// <summary>The OPAIS entity type as published (for example Disproportionate Share Hospital, Critical Access Hospital, Federally Qualified Health Center).</summary>
    [Required]
    [MaxLength(MaxLengthValues.EntityType)]
    public string EntityType { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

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

    /// <summary>The Medicare provider number (CCN) the entity lists; the link to <see cref="Facility"/>.</summary>
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed]
    public string? Ccn { get; set; }

    public DateTime? ParticipatingSince { get; set; }

    /// <summary>The date the entity left the program, or null while it participates.</summary>
    public DateTime? TerminatedDate { get; set; }

    public int? ContractPharmacyCount { get; set; }
}
