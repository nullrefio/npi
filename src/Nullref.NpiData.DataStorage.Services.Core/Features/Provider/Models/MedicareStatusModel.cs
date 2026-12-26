using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// What the CMS Medicare enrollment files say about a provider. The whole model is <c>null</c> on <see cref="ProviderModel.Medicare"/> when
/// none of the four files has the NPI: that is "no Medicare data", never "not enrolled". Within the model a section is empty or null
/// when its own file has no row, and the flags are only ever <c>true</c> (a file that lists eligible providers cannot say "no").
/// </summary>
[ReadOnly(true)]
public class MedicareStatusModel : AbstractValidatableModel, IModel
{
    /// <summary>True when the Public Provider Enrollment file lists at least one enrollment.</summary>
    [Required]
    public bool Enrolled { get; internal set; }

    /// <summary>The distinct states of the enrollments, sorted.</summary>
    [Required]
    public List<string> EnrollmentStates { get; internal set; } = [];

    /// <summary>The distinct CMS provider types of the enrollments (for example "PRACTITIONER - FAMILY PRACTICE"), sorted.</summary>
    [Required]
    public List<string> EnrollmentTypes { get; internal set; } = [];

    /// <summary>True when the provider is in the Order and Referring file with at least one category; null otherwise (not listed is unknown, not "cannot").</summary>
    public bool? CanOrderAndRefer { get; internal set; }

    public MedicareOrderReferringModel? OrderReferring { get; internal set; }

    /// <summary>True when an opt-out period is in effect today. False means no current period on file.</summary>
    [Required]
    public bool OptedOut { get; internal set; }

    /// <summary>The end of the current opt-out period, when there is one and the file gives it.</summary>
    [LocalDateRange]
    public LocalDate? OptOutUntil { get; internal set; }

    /// <summary>Every opt-out period on file, current first then newest.</summary>
    [Required]
    public List<MedicareOptOutModel> OptOuts { get; internal set; } = [];

    /// <summary>
    /// The date from which the CMS Opioid Treatment Program Providers file lists the provider as a Medicare-enrolled program (the earliest "Medicare ID
    /// effective date" when it lists several sites); <c>null</c> when the file does not list the provider, which is no data and not "not a program".
    /// </summary>
    [LocalDateRange]
    public LocalDate? OpioidTreatmentProgramSince { get; internal set; }

    /// <summary>True when the revocation file lists the provider.</summary>
    [Required]
    public bool Revoked { get; internal set; }

    [Required]
    public List<MedicareRevocationModel> Revocations { get; internal set; } = [];

    /// <summary>
    /// True when a CMS "Pending Initial Logging and Tracking" file lists the provider: an initial enrollment application has been received and is not yet finished.
    /// The files give no date or status. False only means not listed in the files loaded, never "not pending".
    /// </summary>
    [Required]
    public bool EnrollmentPending { get; internal set; }

    /// <summary>Which pending file or files list the provider (physician, non-physician), sorted. Empty when <see cref="EnrollmentPending"/> is false.</summary>
    [Required]
    public List<PendingEnrollmentCategoryConstants> EnrollmentPendingCategories { get; internal set; } = [];

    /// <summary>
    /// The earliest revalidation due date on or after today in the CMS Revalidation Due Date List, when the provider has one. CMS publishes a date for
    /// only about one enrollment in ten, so null says nothing. Dates already past are not shown (the file does not say whether the enrollment was revalidated since).
    /// </summary>
    [LocalDateRange]
    public LocalDate? RevalidationDueDate { get; internal set; }

    /// <summary>
    /// The organizations the clinician bills Medicare through (PPEF reassignments), sorted by name then NPI. Empty when the PPEF
    /// reassignment files have none for the clinician, which is no data and not "bills through nobody". <b>Billing is not employment.</b>
    /// </summary>
    [Required]
    public List<MedicareBillsThroughModel> BillsThrough { get; internal set; } = [];

    /// <summary>The Medicare provider types of the clinician's enrollments: primary types first, then secondary specialties (PPEF), each with its crosswalked NUCC names.</summary>
    [Required]
    public List<MedicareSpecialtyModel> MedicareSpecialties { get; internal set; } = [];

    /// <summary>The practice locations (city, state, ZIP) of the clinician's enrollments (PPEF), distinct and sorted by state, city, ZIP.</summary>
    [Required]
    public List<MedicareEnrollmentLocationModel> EnrollmentLocations { get; internal set; } = [];
}
