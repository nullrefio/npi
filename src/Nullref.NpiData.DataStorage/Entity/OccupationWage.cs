namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A BLS Occupational Employment and Wage Statistics (OEWS) row (plan W7.3): wages for one occupation in one metropolitan or nonmetropolitan
/// area. These are market wages for an occupation in a place and <b>never a provider's pay</b>. Only SOC major groups 29 and 31 are kept. A figure
/// BLS suppresses is null. Written only by the <c>BlsOews</c> importer, which replaces the whole table with one survey year.
/// </summary>
public class OccupationWage : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int AreaCode = 7;
        public const int AreaName = 200;
        public const int SocCode = 7;
        public const int OccupationTitle = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The survey year (the May reference period).</summary>
    [Required]
    public int Year { get; set; }

    /// <summary>The OEWS area code: a CBSA code for a metropolitan area, a BLS nonmetropolitan area code otherwise.</summary>
    [Required]
    [MaxLength(MaxLengthValues.AreaCode)]
    [Indexed(name: "AreaSoc", columnIndex: 0)]
    public string AreaCode { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.AreaName)]
    public string? AreaName { get; set; }

    /// <summary>The standard occupational classification code, for example <c>29-1171</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.SocCode)]
    [Indexed(name: "AreaSoc", columnIndex: 1)]
    public string SocCode { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.OccupationTitle)]
    public string? OccupationTitle { get; set; }

    public int? Employment { get; set; }

    public decimal? HourlyMedian { get; set; }

    public decimal? AnnualP10 { get; set; }

    public decimal? AnnualP25 { get; set; }

    public decimal? AnnualMedian { get; set; }

    public decimal? AnnualP75 { get; set; }

    public decimal? AnnualP90 { get; set; }
}
