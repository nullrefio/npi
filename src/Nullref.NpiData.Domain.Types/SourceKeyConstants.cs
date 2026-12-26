namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// What a data source is matched to a record by. Shown in the source catalog so a reader knows what "matched" means for it. Not stored.
/// </summary>
public enum SourceKeyConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>Matched to a provider by its NPI.</summary>
    [Display(Name = "NPI")]
    [Description("Matched to a provider by its NPI.")]
    Npi = 1,

    /// <summary>Matched to a provider by state license number.</summary>
    [Display(Name = "License number")]
    [Description("Matched to a provider by state license number.")]
    LicenseNumber = 2,

    /// <summary>Matched to a facility by its CMS Certification Number or enrollment.</summary>
    [Display(Name = "Facility")]
    [Description("Matched to a facility by its CMS Certification Number or enrollment.")]
    Facility = 3,

    /// <summary>Describes a place (ZIP code, county, locality or metro area), never a provider.</summary>
    [Display(Name = "Geography")]
    [Description("Describes a place (ZIP code, county, locality or metro area), never a provider.")]
    Geography = 4,

    /// <summary>A lookup of its own, not linked to providers.</summary>
    [Display(Name = "Standalone")]
    [Description("A lookup of its own, not linked to providers.")]
    Standalone = 5,
}
