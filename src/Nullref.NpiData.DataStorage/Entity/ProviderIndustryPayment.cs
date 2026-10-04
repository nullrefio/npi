namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// What CMS Open Payments says a provider received from reporting companies in one program year and one category: the total, the number of
/// payments and (general payments only) the largest nature of payment. <b>Totals only</b>: no individual payment, payer or product is ever
/// stored. A provider without a row is not in the file (<b>no data</b>), never "no payments". Written only by the three
/// <c>CmsOpenPayments*</c> importers (one per file, one category each), which replace the rows of their own category.
/// </summary>
public class ProviderIndustryPayment : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TopNatureOfPayment = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ProviderCategory", columnIndex: 0)]
    public Guid ProviderId { get; set; }

    [Required]
    [EnumConstraint(typeof(IndustryPaymentCategoryConstants))]
    [Indexed(name: "ProviderCategory", columnIndex: 1)]
    public IndustryPaymentCategoryConstants Category { get; set; } = IndustryPaymentCategoryConstants.General;

    [Required]
    public int ProgramYear { get; set; }

    /// <summary>Whole US dollars (rounded once, from the sum of the cents). Can be negative when refunds outweigh payments.</summary>
    [Required]
    public long TotalDollars { get; set; }

    [Required]
    public int PaymentCount { get; set; }

    /// <summary>The nature of payment with the largest total, for example "Consulting Fee". General payments only.</summary>
    [MaxLength(MaxLengthValues.TopNatureOfPayment)]
    public string? TopNatureOfPayment { get; set; }

    // Navigation properties
    public virtual Provider Provider { get; set; }
}
