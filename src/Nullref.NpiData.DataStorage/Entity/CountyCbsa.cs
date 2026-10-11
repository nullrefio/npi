namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The metropolitan or micropolitan area a county belongs to (plan W7.1), from the Census / OMB CBSA delineation file. A county in no CBSA has no
/// row. Written only by the <c>CensusCbsaDelineation</c> importer, which replaces the whole table. Metropolitan divisions are not kept: the BLS
/// wage areas this joins to are CBSAs.
/// </summary>
public class CountyCbsa : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CountyFips = 5;
        public const int CbsaCode = 5;
        public const int CbsaTitle = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(isUnique: true)]
    public string CountyFips { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.CbsaCode)]
    [Indexed]
    public string CbsaCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.CbsaTitle)]
    public string CbsaTitle { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(CbsaMetroTypeConstants))]
    public CbsaMetroTypeConstants MetroType { get; set; } = CbsaMetroTypeConstants.Metro;
}
