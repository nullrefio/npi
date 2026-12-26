namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One hospital's cost report from the CMS Hospital Provider Cost Report public use file (plan executive phase 1, G6; source <c>CmsHospitalCostReport</c>, kind 59). One
/// row per CCN: when the file holds several reports for a CCN, the one with the latest fiscal year end is kept and, on a tie, the longest period. The file year is
/// <b>not</b> the fiscal year (the 2024 file holds fiscal years ending in 2023, 2024 and 2025), so both are stored. Self-reported to CMS and a year or more old. Contract
/// labor is a CMS cost-report line (direct patient care) and can include contracted physician groups. The hospital's name and address are not stored: <see cref="Facility"/>
/// and NPPES have them. Whole dollars. Replaced as a snapshot; not linked to a provider.
/// </summary>
public class HospitalCostReport : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Ccn = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Ccn)]
    [Indexed(isUnique: true)]
    public string Ccn { get; set; } = string.Empty;

    /// <summary>The report record number (<c>rpt_rec_num</c>) of the report kept.</summary>
    [Required]
    public long ReportRecordNumber { get; set; }

    /// <summary>The year of the file (the run's data year).</summary>
    [Required]
    public int FileYear { get; set; }

    [Required]
    public DateTime FiscalYearBegin { get; set; }

    [Required]
    public DateTime FiscalYearEnd { get; set; }

    /// <summary>CMS provider type code (1 short term, 2 long term, and so on).</summary>
    public int? ProviderTypeCode { get; set; }

    /// <summary>CMS type of control code (1 to 13: voluntary nonprofit, proprietary, government kinds).</summary>
    public int? TypeOfControlCode { get; set; }

    /// <summary>True for rural, false for urban, null when CMS gives neither.</summary>
    public bool? IsRural { get; set; }

    public int? Beds { get; set; }

    /// <summary>Full-time equivalent employees on payroll.</summary>
    public decimal? FteEmployees { get; set; }

    public decimal? InternResidentFte { get; set; }

    /// <summary>Total salaries (adjusted), the cost report line paired with contract labor.</summary>
    public long? TotalSalaries { get; set; }

    /// <summary>Contract labor, direct patient care.</summary>
    public long? ContractLaborDirectPatientCare { get; set; }

    public long? TotalPatientRevenue { get; set; }

    public long? NetPatientRevenue { get; set; }

    public long? NetIncome { get; set; }

    public long? TotalCosts { get; set; }

    public long? UncompensatedCareCost { get; set; }
}
