namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The overall answer of <c>GET api/health</c>. Not stored.
/// </summary>
public enum HealthStatusConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>The database answers and every monitored source has loaded within its cadence.</summary>
    [Display(Name = "Healthy")]
    [Description("The database answers and every monitored source has loaded within its cadence.")]
    Healthy = 1,

    /// <summary>The database answers, but at least one monitored source is stale or has never loaded.</summary>
    [Display(Name = "Degraded")]
    [Description("The database answers, but at least one monitored source is stale or has never loaded.")]
    Degraded = 2,

    /// <summary>The database cannot be reached.</summary>
    [Display(Name = "Unhealthy")]
    [Description("The database cannot be reached.")]
    Unhealthy = 3,
}
