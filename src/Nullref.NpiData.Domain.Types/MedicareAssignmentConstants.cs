namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Whether a clinician or group accepts Medicare assignment, as CMS publishes it in the Doctors and Clinicians file
/// (<c>ind_assgn</c> / <c>grp_assgn</c>). Stored in <c>provider_clinician_profile.accepts_medicare_assignment</c> and
/// <c>provider_group_affiliation.accepts_medicare_assignment</c>.
/// </summary>
public enum MedicareAssignmentConstants
{
    /// <summary>Not published.</summary>
    [Display(Name = "Unknown")]
    [Description("Not published.")]
    Unknown = 0,

    /// <summary>Accepts Medicare assignment (CMS Y).</summary>
    [Display(Name = "Yes")]
    [Description("Accepts Medicare assignment (CMS Y).")]
    Yes = 1,

    /// <summary>Accepts it for some claims or locations (CMS M).</summary>
    [Display(Name = "Varies")]
    [Description("Accepts it for some claims or locations (CMS M).")]
    Maybe = 2,
}
