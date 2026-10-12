namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// One row of the CMS Clinician Public Reporting "Overall MIPS Performance" file (the latest performance year only): the final score and the four
/// category scores one clinician has under one reporting source (individual, group, APM and so on) and, for group and APM rows, one organization
/// (<see cref="OrgPacId"/>). A clinician can have several rows. Every score can be null (a category that did not apply, or CMS gave none): a missing
/// score is never a zero. Names and the facility-based scoring columns of the file are not imported. A provider without a row is not in the file
/// (<b>no data</b>). Written only by the <c>CmsMipsClinician</c> importer, which replaces the whole table.
/// </summary>
public class ProviderMipsScore : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ReportingSource = 20;
        public const int OrgPacId = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The MIPS performance year of the file.</summary>
    [Required]
    public int PerformanceYear { get; set; }

    /// <summary>As the file words it: individual, group, apm, subgroup, virtual group.</summary>
    [Required]
    [MaxLength(MaxLengthValues.ReportingSource)]
    public string ReportingSource { get; set; } = string.Empty;

    /// <summary>The PAC ID of the group, APM entity or virtual group the score belongs to; null for an individual score.</summary>
    [MaxLength(MaxLengthValues.OrgPacId)]
    public string? OrgPacId { get; set; }

    public decimal? FinalScore { get; set; }

    public decimal? QualityScore { get; set; }

    public decimal? PromotingInteroperabilityScore { get; set; }

    public decimal? ImprovementActivitiesScore { get; set; }

    public decimal? CostScore { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
