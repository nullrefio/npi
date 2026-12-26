namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An entry of a state Medicaid agency's published exclusion, suspension or termination list that names the provider's NPI (exact NPI only, plan E-D3).
/// One row per provider and list entry; the rows of one state are replaced together by that state's importer. Written only by the <c>StateMedicaid*</c> importers.
/// Names, addresses, licence numbers, dates of birth and provider IDs in the lists are never imported. Wording of <see cref="ActionText"/> is the state's.
/// </summary>
public class ProviderStateMedicaidExclusion : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int StateCode = 2;
        public const int ListName = 100;
        public const int ActionText = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    [Required]
    [Indexed]
    [MaxLength(MaxLengthValues.StateCode)]
    public string StateCode { get; set; } = string.Empty;

    /// <summary>The list as the state names it, for example "NYS Medicaid Exclusion List".</summary>
    [Required]
    [MaxLength(MaxLengthValues.ListName)]
    public string ListName { get; set; } = string.Empty;

    /// <summary>The action or reason as the state lists it (exclusion, suspension, termination, a reason text or a code). Null when the list gives none. Never paraphrased.</summary>
    [MaxLength(MaxLengthValues.ActionText)]
    public string? ActionText { get; set; }

    public DateTime? EffectiveDate { get; set; }

    /// <summary>The end of a fixed term. Null when the list says Permanent or Indefinite, or gives no end.</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>Set when the list states a reinstatement. No file read so far carries one on its main list.</summary>
    public DateTime? ReinstatementDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
