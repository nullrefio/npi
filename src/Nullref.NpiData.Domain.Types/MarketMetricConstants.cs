namespace Nullref.NpiData.Domain.Types;

/// <summary>The county metrics of the opportunity map (executive release, V3). Append only; the numbers are stored and sent.</summary>
public enum MarketMetricConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>Active clinicians of the specialty or field per 100,000 residents.</summary>
    [Display(Name = "Supply per 100,000")]
    [Description("Active clinicians of the specialty or field per 100,000 residents.")]
    SupplyPer100k = 1,

    /// <summary>The share of clinicians with a known graduation year who graduated 30 or more years ago.</summary>
    [Display(Name = "Retirement exposure")]
    [Description("The share of clinicians with a known graduation year who graduated 30 or more years ago.")]
    RetirementExposure = 2,

    /// <summary>New NPI registrations in the last 12 months per 100,000 residents.</summary>
    [Display(Name = "New registrations per 100,000")]
    [Description("New NPI registrations in the last 12 months per 100,000 residents.")]
    NewNpiPer100k = 3,

    /// <summary>The county's supply per 100,000 as a percent of the national rate.</summary>
    [Display(Name = "Supply gap")]
    [Description("The county's supply per 100,000 as a percent of the national rate.")]
    SupplyGap = 4,

    /// <summary>The share of clinicians licensed in three or more states. Only when the recruiter signals are switched on.</summary>
    [Display(Name = "Licensed in 3+ states")]
    [Description("The share of clinicians licensed in three or more states. Only when the recruiter signals are switched on.")]
    LocumReadyShare = 5,
}
