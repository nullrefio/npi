namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A HRSA Health Professional Shortage Area designation in one county, from the HRSA HPSA detail files. One row per HPSA and county (deduplicated by the importer; the composite index is not unique)
/// (a multi-county HPSA has several). A lookup, not a provider attribute: providers are linked to it only through the county of their practice
/// ZIP (<see cref="ZipCounty"/>), which is <b>approximate</b>. Written only by the <c>HrsaHpsa</c> importer, which replaces the rows of the
/// disciplines present in the file.
/// </summary>
public class ShortageArea : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int HpsaId = 20;
        public const int CountyFips = 5;
        public const int Name = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.HpsaId)]
    [Indexed(name: "HpsaCounty", columnIndex: 0)]
    public string HpsaId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(name: "HpsaCounty", columnIndex: 1)]
    public string CountyFips { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(HpsaDisciplineConstants))]
    [Indexed]
    public HpsaDisciplineConstants Discipline { get; set; } = HpsaDisciplineConstants.PrimaryCare;

    [Required]
    [EnumConstraint(typeof(HpsaDesignationTypeConstants))]
    public HpsaDesignationTypeConstants DesignationType { get; set; } = HpsaDesignationTypeConstants.Geographic;

    [Required]
    [EnumConstraint(typeof(HpsaStatusConstants))]
    public HpsaStatusConstants Status { get; set; } = HpsaStatusConstants.Designated;

    /// <summary>The HRSA priority score (higher means greater need).</summary>
    public int? Score { get; set; }

    /// <summary>Whether HRSA classes the area as rural; null when not stated.</summary>
    public bool? IsRural { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;
}
