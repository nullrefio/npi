namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A secondary practice location NPPES lists for a provider (the NPPES "Practice Location Reference File", plan X1). The provider's main practice
/// address stays on <see cref="Provider"/>. Written only by the <c>NppesPracticeLocation</c> importer: the monthly file replaces every row, a weekly
/// file replaces the rows of the NPIs it lists. The fax column is not read.
/// </summary>
public class ProviderPracticeLocation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int AddressLine = 55;
        public const int City = 40;
        public const int State = 40;
        public const int PostalCode = 20;
        public const int PostalCode5 = 5;
        public const int CountryCode = 2;
        public const int Phone = 20;
        public const int PhoneExtension = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ProviderId { get; set; }

    /// <summary>The position in the file among the provider's rows, from 1.</summary>
    [Required]
    public int Ordinal { get; set; }

    [MaxLength(MaxLengthValues.AddressLine)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.AddressLine)]
    public string? AddressLine2 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    [Indexed(name: "SecondaryLocation", columnIndex: 1)]
    public string? City { get; set; }

    /// <summary>A 2-letter code for US addresses, free text for foreign ones.</summary>
    [MaxLength(MaxLengthValues.State)]
    [Indexed(name: "SecondaryLocation", columnIndex: 0)]
    public string? State { get; set; }

    /// <summary>As NPPES wrote it.</summary>
    [MaxLength(MaxLengthValues.PostalCode)]
    public string? PostalCode { get; set; }

    /// <summary>Derived: the first five digits of <see cref="PostalCode"/> for a US address (the rule of <c>Provider.PracticePostalCode5</c>).</summary>
    [MaxLength(MaxLengthValues.PostalCode5)]
    [Indexed]
    public string? PostalCode5 { get; set; }

    [MaxLength(MaxLengthValues.CountryCode)]
    public string? CountryCode { get; set; }

    /// <summary>Digits only.</summary>
    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    [MaxLength(MaxLengthValues.PhoneExtension)]
    public string? PhoneExtension { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
