namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Which address a provider search applies its state, city and ZIP filters to.
/// A search filter only: never stored.
/// </summary>
public enum ProviderSearchAddressConstants
{
    /// <summary>Not set. Treated as the practice location.</summary>
    [Display(Name = "Unknown")]
    [Description("Not set. Treated as the practice location.")]
    Unknown = 0,

    /// <summary>The address where the provider works.</summary>
    [Display(Name = "Practice location")]
    [Description("The address where the provider works.")]
    PracticeLocation = 1,

    /// <summary>The mailing address.</summary>
    [Display(Name = "Mailing")]
    [Description("The mailing address.")]
    Mailing = 2,

    /// <summary>Either the practice location or the mailing address.</summary>
    [Display(Name = "Any")]
    [Description("Either the practice location or the mailing address.")]
    Any = 3,
}
