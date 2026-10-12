namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// An additional name NPPES lists for an organization (the NPPES "Other Name Reference File", plan X1): a doing-business-as name, a former legal
/// business name or another name. The main file carries at most one; this file carries all of them. Written only by the <c>NppesOtherName</c> importer.
/// </summary>
public class ProviderOtherName : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>As NPPES wrote it (a trigram index over this column is created by <c>Scripts/Always/020_trigram_indexes.sql</c>).</summary>
    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>NPPES code 3 doing business as, 4 former legal business name, 5 other name.</summary>
    [Required]
    [EnumConstraint(typeof(ProviderOtherNameTypeConstants))]
    public ProviderOtherNameTypeConstants NameType { get; set; } = ProviderOtherNameTypeConstants.DoingBusinessAs;

    /// <summary>The date NPPES created the entry.</summary>
    public DateTime? CreatedDate { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
