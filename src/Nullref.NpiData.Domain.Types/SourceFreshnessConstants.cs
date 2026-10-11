namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Whether one source has loaded recently enough, judged against its configured cadence. Not stored.
/// </summary>
public enum SourceFreshnessConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>The last successful load is within the source's cadence.</summary>
    [Display(Name = "Fresh")]
    [Description("The last successful load is within the source's cadence.")]
    Fresh = 1,

    /// <summary>The last successful load is older than the source's cadence.</summary>
    [Display(Name = "Stale")]
    [Description("The last successful load is older than the source's cadence.")]
    Stale = 2,

    /// <summary>The source is monitored but has never loaded successfully.</summary>
    [Display(Name = "Missing")]
    [Description("The source is monitored but has never loaded successfully.")]
    Missing = 3,
}
