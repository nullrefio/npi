namespace Nullref.NpiData.Domain.Types;

/// <summary>Which CMS Open Payments file a total comes from. Stored in <c>provider_industry_payment.category</c>.</summary>
public enum IndustryPaymentCategoryConstants
{
    /// <summary>General payments: consulting, meals, travel, speaker fees and similar.</summary>
    [Display(Name = "General payments")]
    [Description("General payments such as consulting fees, meals and travel.")]
    General = 1,

    /// <summary>Research payments made to or on behalf of a principal investigator.</summary>
    [Display(Name = "Research payments")]
    [Description("Research payments to a principal investigator.")]
    Research = 2,

    /// <summary>Ownership or investment interests held by a physician or family member.</summary>
    [Display(Name = "Ownership and investment interests")]
    [Description("Ownership or investment interests.")]
    Ownership = 3,
}
