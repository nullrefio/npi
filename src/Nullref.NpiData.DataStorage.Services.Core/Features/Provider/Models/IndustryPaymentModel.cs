using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// What CMS Open Payments reports a provider received in one category and program year: totals only, never an individual payment, payer or
/// product. Reporting is required by law and a payment is not evidence of wrongdoing. Not searchable and not sortable: it is shown on the provider
/// page only. The provider is simply not in the file when there is no entry; that says nothing about payments.
/// </summary>
[ReadOnly(true)]
public class IndustryPaymentModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(IndustryPaymentCategoryConstants))]
    public IndustryPaymentCategoryConstants Category { get; internal set; }

    [Required]
    public int ProgramYear { get; internal set; }

    /// <summary>Whole US dollars; can be negative when refunds outweigh payments.</summary>
    [Required]
    public long TotalDollars { get; internal set; }

    [Required]
    public int PaymentCount { get; internal set; }

    /// <summary>The nature of payment with the largest total (general payments only).</summary>
    [MaxLength(DbEntity.ProviderIndustryPayment.MaxLengthValues.TopNatureOfPayment)]
    public string? TopNatureOfPayment { get; internal set; }
}
