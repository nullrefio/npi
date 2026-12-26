namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A Medicare Physician Fee Schedule payment locality for one year (plan W6): the GPCI file's locality, named and placed in a state. A locality is the
/// pair of a Medicare Administrative Contractor number and a two digit locality code. Written only by the <c>CmsPhysicianFeeSchedule</c> importer,
/// which replaces one year at a time (the current and the previous year are kept).
/// </summary>
public class FeeScheduleLocality : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int CarrierNumber = 5;
        public const int LocalityCode = 2;
        public const int Name = 200;
        public const int State = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "Locality", columnIndex: 0)]
    public int Year { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.CarrierNumber)]
    [Indexed(name: "Locality", columnIndex: 1)]
    public string CarrierNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LocalityCode)]
    [Indexed(name: "Locality", columnIndex: 2)]
    public string LocalityCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>The state of the GPCI listing (two letters); <c>HI</c> for the Hawaii / Guam locality.</summary>
    [MaxLength(MaxLengthValues.State)]
    public string? State { get; set; }
}
