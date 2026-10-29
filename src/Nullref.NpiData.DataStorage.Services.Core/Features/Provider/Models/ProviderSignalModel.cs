using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;
using NodaTime;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// The dated facts behind the "Licenses and billing" line of a provider page (executive release V6), counted from the state board files and the CMS PPEF
/// reassignments. Only present while <c>Features:RecruiterSignals</c> is on, and only when at least one fact exists. They are counts and dates, never a score or a
/// prediction; billing through an organization is not employment, and a fact that is missing here is not a "no".
/// </summary>
[ReadOnly(true)]
public class ProviderSignalModel : AbstractValidatableModel, IModel
{
    /// <summary>The number of states with a board license that matches one NPPES lists for the provider. Zero is not shown as a fact.</summary>
    [Required]
    public int LicenseStateCount { get; internal set; }

    /// <summary>The state of the most recently issued board license outside the practice state; null when there is none.</summary>
    [MaxLength(2)]
    public string? LatestOutOfStateLicenseState { get; internal set; }

    /// <summary>The issue date of that license as the board publishes it; null when there is none.</summary>
    [LocalDateRange]
    public LocalDate? LatestOutOfStateLicenseIssueDate { get; internal set; }

    /// <summary>The number of organizations the clinician bills Medicare through. Billing, not employment.</summary>
    [Required]
    public int BillingOrganizationCount { get; internal set; }
}
