namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The yes/no flags CMS publishes for an <b>organization</b> owner of a facility enrollment (plan executive phase 1, G5). Append only; the numbers are stored
/// nowhere but are part of the API contract. <see cref="NonePublished"/> is not a flag: it selects owners (or facilities) for which CMS left every flag empty.
/// </summary>
public enum OwnershipFlagConstants
{
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    [Display(Name = "Private equity company")]
    [Description("CMS marked the organization owner as a private equity company.")]
    PrivateEquity = 1,

    [Display(Name = "Holding company")]
    [Description("CMS marked the organization owner as a holding company.")]
    HoldingCompany = 2,

    [Display(Name = "Real estate investment trust")]
    [Description("CMS marked the organization owner as a real estate investment trust.")]
    Reit = 3,

    [Display(Name = "For profit")]
    [Description("CMS marked the organization owner as a for-profit organization.")]
    ForProfit = 4,

    [Display(Name = "Non-profit")]
    [Description("CMS marked the organization owner as a non-profit organization.")]
    NonProfit = 5,

    [Display(Name = "No flag published")]
    [Description("CMS left every flag empty for the owner or the facility.")]
    NonePublished = 6,
}
