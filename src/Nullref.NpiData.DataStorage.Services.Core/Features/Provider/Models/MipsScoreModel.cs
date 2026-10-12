using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// One MIPS score of a clinician from the CMS Clinician Public Reporting file, for one reporting source (individual, group, APM and so on). A score is
/// not a full measure of quality, many clinicians are exempt or report as a group, and a missing score (<c>null</c>) is never a zero. Not searchable and
/// not sortable: shown on the provider page only.
/// </summary>
[ReadOnly(true)]
public class MipsScoreModel : AbstractValidatableModel, IModel
{
    [Required]
    public int PerformanceYear { get; internal set; }

    /// <summary>As CMS words it: individual, group, apm, subgroup, virtual group.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderMipsScore.MaxLengthValues.ReportingSource)]
    public string ReportingSource { get; internal set; } = string.Empty;

    /// <summary>The PAC ID of the group, APM entity or virtual group; <c>null</c> for an individual score.</summary>
    [MaxLength(DbEntity.ProviderMipsScore.MaxLengthValues.OrgPacId)]
    public string? OrgPacId { get; internal set; }

    public decimal? FinalScore { get; internal set; }

    public decimal? QualityScore { get; internal set; }

    public decimal? PromotingInteroperabilityScore { get; internal set; }

    public decimal? ImprovementActivitiesScore { get; internal set; }

    public decimal? CostScore { get; internal set; }
}
