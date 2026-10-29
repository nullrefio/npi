using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;

/// <summary>Which built-but-unreleased features are switched on (plan W-D8). The website reads this to decide what to show.</summary>
[ReadOnly(true)]
public class FeatureFlagsModel : AbstractValidatableModel, IModel
{
    /// <summary>The bulk verify upload (W4.1).</summary>
    [Required]
    public bool BulkVerify { get; internal set; }

    /// <summary>The public HHS-OIG exclusion notice on the provider page.</summary>
    [Required]
    public bool ExclusionBanner { get; internal set; }

    /// <summary>The recruiter signal filters, presets and provider page lines (executive release, V6).</summary>
    [Required]
    public bool RecruiterSignals { get; internal set; }

    /// <summary>
    /// The date of the oldest recorded change in the change feed, null while the feed is empty. The "recently moved" filter is shown only once the feed has at
    /// least <see cref="ChangeHistoryDaysForRecentlyMoved"/> days of history, because a shorter feed would read as "nobody moved".
    /// </summary>
    [LocalDateRange]
    public LocalDate? ChangeHistoryStart { get; internal set; }

    /// <summary>The days of change history the "recently moved" filter needs before it appears.</summary>
    public const int ChangeHistoryDaysForRecentlyMoved = 90;
}
