namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A hospital or other facility a clinician is affiliated with (CMS Facility Affiliation file). There is deliberately <b>no
/// foreign key to <see cref="Facility"/></b>: a CCN can be missing from a given version of the facility lookup, exactly as a
/// taxonomy code can be missing from the NUCC lookup. The two are joined by CCN in the service layer. Written only by the
/// <c>CmsFacilityAffiliation</c> importer.
/// </summary>
public class ProviderFacilityAffiliation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FacilityCcn = 6;
        public const int ParentCcn = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    [Required]
    [EnumConstraint(typeof(FacilityTypeConstants))]
    [Indexed(name: "FacilityLink", columnIndex: 1)]
    public FacilityTypeConstants FacilityType { get; set; } = FacilityTypeConstants.Unknown;

    /// <summary>The CMS Certification Number. Leads the <c>FacilityLink</c> composite index, so a CCN-only lookup uses it too.</summary>
    [Required]
    [MaxLength(MaxLengthValues.FacilityCcn)]
    [Indexed(name: "FacilityLink", columnIndex: 0)]
    public string FacilityCcn { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.ParentCcn)]
    public string? ParentCcn { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
