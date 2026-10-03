namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Which providers a search returns by HHS-OIG exclusion status. A search filter only: never stored.
/// </summary>
public enum ExclusionFilterConstants
{
    /// <summary>Not set. Treated as Any.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Treated as Any.")]
    Unknown = 0,

    /// <summary>No filter.</summary>
    [Display(Name = "Any")]
    [Description("No filter.")]
    Any = 1,

    /// <summary>Only providers with an exclusion in effect.</summary>
    [Display(Name = "Excluded only")]
    [Description("Only providers with an exclusion in effect.")]
    ExcludedOnly = 2,

    /// <summary>Providers with no exclusion in effect.</summary>
    [Display(Name = "Not excluded")]
    [Description("Providers with no exclusion in effect.")]
    NotExcluded = 3,
}
