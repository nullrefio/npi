namespace Nullref.NpiData.Domain.Types;

/// <summary>Which CMS pending-enrollment file lists a provider. Stored in <c>provider_medicare_pending.category</c>.</summary>
public enum PendingEnrollmentCategoryConstants
{
    /// <summary>Initial enrollment of a physician or other practitioner is pending.</summary>
    [Display(Name = "Physician")]
    [Description("Pending initial enrollment of a physician or other practitioner.")]
    Physician = 1,

    /// <summary>Initial enrollment of a non-physician practitioner or supplier is pending.</summary>
    [Display(Name = "Non-physician")]
    [Description("Pending initial enrollment of a non-physician.")]
    NonPhysician = 2,
}
