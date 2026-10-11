namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The Medicare Physician Fee Schedule amount of one code in one locality for one year (plan W6), computed by the importer as
/// <c>[(work RVU x work GPCI) + (practice expense RVU x PE GPCI) + (malpractice RVU x MP GPCI)] x conversion factor</c>, rounded to the cent. A
/// facility or non-facility amount CMS marks "not applicable" is null. Only payable status codes (A, R, T) are kept. No code description is stored:
/// the CMS file's descriptions of CPT codes belong to the AMA. Written only by the <c>CmsPhysicianFeeSchedule</c> importer.
/// </summary>
public class FeeScheduleRate : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int HcpcsCode = 5;
        public const int Modifier = 2;
        public const int CarrierNumber = 5;
        public const int LocalityCode = 2;
        public const int GlobalDays = 3;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "YearCode", columnIndex: 0)]
    public int Year { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.HcpcsCode)]
    [Indexed(name: "YearCode", columnIndex: 1)]
    public string HcpcsCode { get; set; } = string.Empty;

    /// <summary>The CMS modifier of the row: <c>26</c> (professional component), <c>TC</c> (technical component) or null for the global amount.</summary>
    [MaxLength(MaxLengthValues.Modifier)]
    public string? Modifier { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.CarrierNumber)]
    public string CarrierNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LocalityCode)]
    public string LocalityCode { get; set; } = string.Empty;

    public decimal? NonFacilityAmount { get; set; }

    public decimal? FacilityAmount { get; set; }

    [MaxLength(MaxLengthValues.GlobalDays)]
    public string? GlobalDays { get; set; }
}
