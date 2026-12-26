namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// What kind of change a <c>ProviderChange</c> row records (plan W3.1). <b>Append-only</b>: the numbers are stored and part of the feed.
/// </summary>
public enum ProviderChangeTypeConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>A new NPI appeared in the NPPES registry.</summary>
    [Display(Name = "NewProvider")]
    [Description("A new NPI appeared in the NPPES registry.")]
    NewProvider = 1,

    /// <summary>The NPI was deactivated.</summary>
    [Display(Name = "Deactivated")]
    [Description("The NPI was deactivated.")]
    Deactivated = 2,

    /// <summary>A deactivated NPI was reactivated.</summary>
    [Display(Name = "Reactivated")]
    [Description("A deactivated NPI was reactivated.")]
    Reactivated = 3,

    /// <summary>The provider name or organization name changed.</summary>
    [Display(Name = "NameChanged")]
    [Description("The provider name or organization name changed.")]
    NameChanged = 4,

    /// <summary>The practice location address changed.</summary>
    [Display(Name = "PracticeAddressChanged")]
    [Description("The practice location address changed.")]
    PracticeAddressChanged = 5,

    /// <summary>The mailing address changed.</summary>
    [Display(Name = "MailingAddressChanged")]
    [Description("The mailing address changed.")]
    MailingAddressChanged = 6,

    /// <summary>The taxonomy (specialty) or license listing changed.</summary>
    [Display(Name = "TaxonomyChanged")]
    [Description("The taxonomy (specialty) or license listing changed.")]
    TaxonomyChanged = 7,

    /// <summary>The credential text changed.</summary>
    [Display(Name = "CredentialChanged")]
    [Description("The credential text changed.")]
    CredentialChanged = 8,

    /// <summary>The NPI was added to the HHS-OIG exclusion list.</summary>
    [Display(Name = "ExclusionAdded")]
    [Description("The NPI was added to the HHS-OIG exclusion list.")]
    ExclusionAdded = 9,

    /// <summary>The NPI is no longer listed as excluded by HHS-OIG (removed or reinstated).</summary>
    [Display(Name = "ExclusionRemoved")]
    [Description("The NPI is no longer listed as excluded by HHS-OIG (removed or reinstated).")]
    ExclusionRemoved = 10,

    /// <summary>A Medicare revocation appeared.</summary>
    [Display(Name = "MedicareRevoked")]
    [Description("A Medicare revocation appeared.")]
    MedicareRevoked = 11,

    /// <summary>A Medicare opt-out period appeared.</summary>
    [Display(Name = "MedicareOptOutStarted")]
    [Description("A Medicare opt-out period appeared.")]
    MedicareOptOutStarted = 12,

    /// <summary>A Medicare opt-out period is no longer listed.</summary>
    [Display(Name = "MedicareOptOutEnded")]
    [Description("A Medicare opt-out period is no longer listed.")]
    MedicareOptOutEnded = 13,

    /// <summary>A state license status changed. Reserved: not detected yet.</summary>
    [Display(Name = "LicenseStatusChanged")]
    [Description("A state license status changed. Reserved: not detected yet.")]
    LicenseStatusChanged = 14,

    /// <summary>A pending Medicare enrollment appeared. Written by the pending enrollment importers.</summary>
    [Display(Name = "PendingEnrollmentAdded")]
    [Description("A pending Medicare enrollment appeared. Written by the pending enrollment importers.")]
    PendingEnrollmentAdded = 15,

    /// <summary>A pending Medicare enrollment cleared. Written by the pending enrollment importers.</summary>
    [Display(Name = "PendingEnrollmentCleared")]
    [Description("A pending Medicare enrollment cleared. Written by the pending enrollment importers.")]
    PendingEnrollmentCleared = 16,
}
