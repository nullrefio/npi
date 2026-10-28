namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// The organizations an individual provider bills Medicare through (plan executive phase 1, G1), computed from the CMS PPEF reassignments: one row per
/// individual provider and billing organization. <b>Billing is not employment</b>: a reassignment says where a clinician sends Medicare payments, not who employs
/// them, and clinicians who do not bill Medicare are not in it. Built by joining <see cref="MedicareReassignment"/> to <see cref="ProviderMedicareEnrollment"/> on
/// both sides; only an organization on the receiving side counts, and individual-to-individual pairs are dropped. Recomputed after the PPEF loads, never imported.
/// </summary>
public class ProviderBillingOrganization : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int IndividualEnrollmentId = 15;
        public const int OrganizationEnrollmentId = 15;
        public const int EnrollmentState = 2;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The individual provider (the clinician). A bare Guid with no foreign key: this is a computed table, replaced whole, and a provider row can be removed.</summary>
    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The provider row of the receiving enrollment's NPI (the organization).</summary>
    [Required]
    [Indexed]
    public Guid OrganizationProviderId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.IndividualEnrollmentId)]
    public string IndividualEnrollmentId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.OrganizationEnrollmentId)]
    public string OrganizationEnrollmentId { get; set; } = string.Empty;

    /// <summary>The state of the organization's enrollment, when CMS published one.</summary>
    [MaxLength(MaxLengthValues.EnrollmentState)]
    public string? EnrollmentState { get; set; }

    /// <summary>The import run that triggered the recompute, when there was one. Not a foreign key: it is a pointer for the reader.</summary>
    public Guid? ComputedFromRunId { get; set; }

    [Required]
    public DateTime ComputedTimestamp { get; set; }
}
