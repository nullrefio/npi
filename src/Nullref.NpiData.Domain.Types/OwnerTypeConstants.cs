namespace Nullref.NpiData.Domain.Types;

/// <summary>Whether a facility owner row names a person or an organization (CMS All Owners files, <c>TYPE - OWNER</c> I or O). Stored in <c>facility_owner.owner_type</c>.</summary>
public enum OwnerTypeConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>A person.</summary>
    [Display(Name = "Individual")]
    [Description("A person.")]
    Individual = 1,

    /// <summary>A company or other organization.</summary>
    [Display(Name = "Organization")]
    [Description("A company or other organization.")]
    Organization = 2,
}
