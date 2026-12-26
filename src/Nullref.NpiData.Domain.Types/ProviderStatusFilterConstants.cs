namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Which providers a search returns by status. A search filter only: never stored.
/// </summary>
public enum ProviderStatusFilterConstants
{
    /// <summary>Not set. Treated as Active.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Treated as Active.")]
    Unknown = 0,

    /// <summary>Providers with no deactivation, or reactivated after it.</summary>
    [Display(Name = "Active")]
    [Description("Providers with no deactivation, or reactivated after it.")]
    Active = 1,

    /// <summary>Providers whose NPI is deactivated.</summary>
    [Display(Name = "Deactivated")]
    [Description("Providers whose NPI is deactivated.")]
    Deactivated = 2,

    /// <summary>Active and deactivated providers.</summary>
    [Display(Name = "All")]
    [Description("Active and deactivated providers.")]
    All = 3,
}
