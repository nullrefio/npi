namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// Dated facts about an active individual provider that a recruiter filter can read (plan executive release, V1.4), computed from our own tables, one row per
/// provider that has at least one of them. <b>Signals are facts, not predictions</b>: nothing here scores or ranks a person, and a missing value means the source
/// does not say (absent is not negative). Behind <c>Features:RecruiterSignals</c>; the table is built either way. Recomputed after the NPPES, state board, PPEF,
/// Doctors and Clinicians and utilization loads, never imported.
/// </summary>
public class ProviderSignal : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int LatestOutOfStateLicenseState = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The individual provider. A bare Guid with no foreign key: the table is replaced whole and a provider row can be removed.</summary>
    [Required]
    [Indexed(isUnique: true)]
    public Guid ProviderId { get; set; }

    /// <summary>Distinct states named on the provider's NPPES taxonomy license fields (0 when none).</summary>
    [Required]
    [Indexed]
    public short LicenseStateCount { get; set; }

    /// <summary>
    /// The issue date of the latest state board license the provider holds in a state other than the practice state, matched on the normalized license number
    /// within a state whose board file is loaded. Null when no such license is known.
    /// </summary>
    [Indexed]
    public DateTime? LatestOutOfStateLicenseIssueDate { get; set; }

    [MaxLength(MaxLengthValues.LatestOutOfStateLicenseState)]
    public string? LatestOutOfStateLicenseState { get; set; }

    /// <summary>Organizations the provider bills Medicare through (<see cref="ProviderBillingOrganization"/> rows; 0 when none). Billing is not employment.</summary>
    [Required]
    [Indexed]
    public short BillingOrganizationCount { get; set; }

    /// <summary>The largest member count among the Doctors and Clinicians groups the provider is listed in. 1 means solo. Null when no group lists a count.</summary>
    [Indexed]
    public int? LargestGroupSize { get; set; }

    /// <summary>
    /// Percentile (0 to 99) of the provider's Medicare services within the same primary taxonomy and practice state, among providers with a non-suppressed count,
    /// for groups of at least <c>MinPercentileGroupSize</c> providers. Null otherwise.
    /// </summary>
    [Indexed]
    public short? MedicareVolumePercentile { get; set; }

    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
