namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An entry of the SAM.gov Exclusions public extract for a provider, matched by <b>exact NPI only</b> (plan E-D3). Only extract rows that carry a usable NPI
/// are ever linked: the NPI column is filled on about 12% of rows, the all-zero placeholder <c>0000000000</c> counts as none, and names are never compared.
/// Written only by the <c>GsaSamExclusions</c> importer. Names, addresses, UEI, CAGE, comments and cross-references in the file are never imported.
/// A listing the extract repeats under several SAM numbers is stored once per SAM number, as published.
/// </summary>
public class ProviderSamExclusion : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int SamNumber = 40;
        public const int Classification = 50;
        public const int Listed = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The record's SAM number as the extract prints it (a GUID in the V2 extract).</summary>
    [Required]
    [MaxLength(MaxLengthValues.SamNumber)]
    public string SamNumber { get; set; } = string.Empty;

    /// <summary>Individual, Firm, Special Entity Designation or Vessel, as listed.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Classification)]
    public string Classification { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Listed)]
    public string? ExclusionProgram { get; set; }

    [MaxLength(MaxLengthValues.Listed)]
    public string? ExclusionType { get; set; }

    /// <summary>The excluding agency's short name as listed (HHS, OPM, ...). Null when the extract leaves it empty.</summary>
    [MaxLength(MaxLengthValues.Listed)]
    public string? ExcludingAgency { get; set; }

    public DateTime? ActiveDate { get; set; }

    /// <summary>Null when the extract says <c>Indefinite</c> (then <see cref="IsIndefinite"/> is true) or gives no date.</summary>
    public DateTime? TerminationDate { get; set; }

    [Required]
    public bool IsIndefinite { get; set; }

    /// <summary>The date SAM created the record (<c>Creation_Date</c>).</summary>
    public DateTime? CreatedInSamDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
