namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A county in a Medicare Physician Fee Schedule payment locality (plan W6), from the CMS "counties included in localities" file. CMS names the
/// counties as free text (several spellings, "ALL OTHER COUNTIES", cross-state suburbs), so the importer resolves them against the Census county list; a
/// name that does not resolve is counted and listed on the run, never guessed. A county that two localities claim keeps the explicit one.
/// </summary>
public class FeeScheduleLocalityCounty : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CarrierNumber = 5;
        public const int LocalityCode = 2;
        public const int CountyFips = 5;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "YearCounty", columnIndex: 0)]
    public int Year { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.CarrierNumber)]
    public string CarrierNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LocalityCode)]
    public string LocalityCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.CountyFips)]
    [Indexed(name: "YearCounty", columnIndex: 1)]
    public string CountyFips { get; set; } = string.Empty;
}
