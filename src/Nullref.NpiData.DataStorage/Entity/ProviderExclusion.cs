namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An entry on the HHS-OIG List of Excluded Individuals/Entities (LEIE) for a provider. Linked by <b>exact NPI only</b>
/// (plan E-D3): LEIE rows without an NPI, or with an NPI that is not in <c>provider</c>, are never linked to anyone. Written only
/// by the <c>OigLeie</c> importer. Names, UPIN, date of birth and addresses in the file are never imported.
/// </summary>
public class ProviderExclusion : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ExclusionTypeCode = 10;
        public const int WaiverState = 2;
        public const int Listed = 50;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The OIG exclusion authority, for example <c>1128a1</c>. Display text comes from <c>ExclusionTypeDisplay</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.ExclusionTypeCode)]
    public string ExclusionTypeCode { get; set; } = string.Empty;

    [Required]
    public DateTime ExclusionDate { get; set; }

    /// <summary>Set when OIG has reinstated the provider. The full file normally lists only exclusions in effect.</summary>
    public DateTime? ReinstatementDate { get; set; }

    public DateTime? WaiverDate { get; set; }

    [MaxLength(MaxLengthValues.WaiverState)]
    public string? WaiverState { get; set; }

    /// <summary>The "general" category as OIG lists it (for example PHYSICIAN (MD)).</summary>
    [MaxLength(MaxLengthValues.Listed)]
    public string? ListedGeneral { get; set; }

    /// <summary>The specialty as OIG lists it.</summary>
    [MaxLength(MaxLengthValues.Listed)]
    public string? ListedSpecialty { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
