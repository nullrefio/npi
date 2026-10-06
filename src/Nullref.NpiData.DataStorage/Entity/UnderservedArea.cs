namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A HRSA Medically Underserved Area or Population (MUA/P) designation in one county (plan X7.1), from the HRSA MUA/P detail file. One row per
/// MUA/P and county (a multi-county designation has several; deduplicated by the importer, the composite index is not unique, the same deviation
/// as <see cref="ShortageArea"/>). A lookup, not a provider attribute: linked to providers only through the county of their practice ZIP, which is
/// <b>approximate</b>. Written only by the <c>HrsaMuaP</c> importer, which replaces the whole table.
/// </summary>
public class UnderservedArea : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int MuaId = 20;
        public const int CountyFips = 5;
        public const int Status = 30;
        public const int GeographyLevel = 30;
        public const int Name = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(name: "CountyMua", columnIndex: 0)]
    public string CountyFips { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.MuaId)]
    [Indexed(name: "CountyMua", columnIndex: 1)]
    public string MuaId { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(MuaDesignationConstants))]
    public MuaDesignationConstants DesignationType { get; set; } = MuaDesignationConstants.Unknown;

    /// <summary>The designation status as HRSA words it (for example "Designated"); withdrawn designations are not stored.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Status)]
    public string Status { get; set; } = string.Empty;

    /// <summary>The Index of Medical Underservice score (0 to 100, lower means more underserved); null when not stated.</summary>
    public decimal? Score { get; set; }

    /// <summary>Whether HRSA classes the area as rural; null when not stated.</summary>
    public bool? IsRural { get; set; }

    /// <summary>The geography the designation covers as HRSA states it: county, census tract, minor civil division.</summary>
    [Required]
    [MaxLength(MaxLengthValues.GeographyLevel)]
    public string GeographyLevel { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;
}
