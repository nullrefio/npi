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

    /// <summary>True when the revocation file lists the provider.</summary>
    [Required]
    public bool Revoked { get; internal set; }

    [Required]
    public List<MedicareRevocationModel> Revocations { get; internal set; } = [];
}
