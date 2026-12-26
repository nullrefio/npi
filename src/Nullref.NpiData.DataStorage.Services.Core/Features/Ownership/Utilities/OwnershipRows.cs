using Nullref.EFCore.Extensions;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Utilities;

/// <summary>The roles CMS lists that are a financial interest (ownership, partnership, mortgage, security) and not an office or a management role.</summary>
public static class OwnershipRoles
{
    /// <summary>34 and 35 5% or greater direct and indirect ownership, 36 mortgage, 37 security, 38 general partnership, 39 limited partnership, 85 and 86 direct and indirect ownership interest (nursing homes).</summary>
    public static readonly IReadOnlySet<string> InterestCodes = new HashSet<string>(StringComparer.Ordinal) { "34", "35", "36", "37", "38", "39", "85", "86" };

    public static bool IsFinancialInterest(string roleCode) => InterestCodes.Contains(roleCode);
}

/// <summary>What the organization owners listed on one enrollment say for each flag: whether any says yes, and whether any answered at all.</summary>
internal sealed class EnrollmentFlags
{
    public string EnrollmentId { get; set; } = string.Empty;

    public bool PrivateEquityYes { get; set; }

    public bool PrivateEquityKnown { get; set; }

    public bool HoldingCompanyYes { get; set; }

    public bool HoldingCompanyKnown { get; set; }

    public bool ReitYes { get; set; }

    public bool ReitKnown { get; set; }

    public bool ForProfitYes { get; set; }

    public bool ForProfitKnown { get; set; }

    public bool NonProfitYes { get; set; }

    public bool NonProfitKnown { get; set; }

    /// <summary>The yes and the answered state of one flag; <see cref="OwnershipFlagConstants.NonePublished"/> is not a flag.</summary>
    public (bool Yes, bool Known) Of(OwnershipFlagConstants flag) => flag switch
    {
        OwnershipFlagConstants.PrivateEquity => (PrivateEquityYes, PrivateEquityKnown),
        OwnershipFlagConstants.HoldingCompany => (HoldingCompanyYes, HoldingCompanyKnown),
        OwnershipFlagConstants.Reit => (ReitYes, ReitKnown),
        OwnershipFlagConstants.ForProfit => (ForProfitYes, ForProfitKnown),
        OwnershipFlagConstants.NonProfit => (NonProfitYes, NonProfitKnown),
        _ => (false, false),
    };

    public bool AnyKnown => PrivateEquityKnown || HoldingCompanyKnown || ReitKnown || ForProfitKnown || NonProfitKnown;
}

/// <summary>An owner row of the list as the query projects it; <see cref="Extensions.ToListModel"/> maps it.</summary>
internal sealed class OwnerRow : IEntity
{
    public string OwnerPacId { get; set; } = string.Empty;

    public string? Name { get; set; }

    public int FacilityCount { get; set; }

    public bool IsPrivateEquity { get; set; }

    public bool IsHoldingCompany { get; set; }

    public bool IsReit { get; set; }

    public bool IsForProfit { get; set; }

    public bool IsNonProfit { get; set; }

    /// <summary>True when any row of the owner has any flag answered (yes or no).</summary>
    public bool AnyFlagPublished { get; set; }
}
