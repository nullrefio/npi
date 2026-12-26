namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// Nursing hours of one nursing home in one calendar quarter, summed from the CMS Payroll Based Journal daily nurse staffing file (plan executive phase 1, G6; source
/// <c>CmsPbjNurseStaffing</c>, kind 60). <b>Daily rows are never stored</b>: the importer streams the file and writes one row per CCN and quarter, and keeps the latest four
/// quarters. Hours are split into employee and contract (CMS names them <c>_emp</c> and <c>_ctr</c>) for three role groups: registered nurses (RN, RN director of nursing,
/// RN administrator), licensed practical nurses (LPN, LPN administrator) and aides (certified nurse aides, nurse aide trainees, medication aides). Self-reported to CMS.
/// A quarter's file replaces the rows of that quarter only.
/// </summary>
public class NursingHomeStaffing : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Ccn = 6;
        public const int Quarter = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed(name: "CcnQuarter", columnIndex: 0)]
    public string Ccn { get; set; } = string.Empty;

    /// <summary>The calendar quarter as CMS writes it: <c>2026Q2</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Quarter)]
    [Indexed(name: "CcnQuarter", columnIndex: 1)]
    public string Quarter { get; set; } = string.Empty;

    /// <summary>Days of the quarter the home reported.</summary>
    [Required]
    public int DaysReported { get; set; }

    /// <summary>Mean daily resident census (MDS census) over the days reported.</summary>
    [Required]
    public decimal MeanCensus { get; set; }

    [Required]
    public decimal RnEmployeeHours { get; set; }

    [Required]
    public decimal RnContractHours { get; set; }

    [Required]
    public decimal LpnEmployeeHours { get; set; }

    [Required]
    public decimal LpnContractHours { get; set; }

    [Required]
    public decimal AideEmployeeHours { get; set; }

    [Required]
    public decimal AideContractHours { get; set; }
}
