namespace Nullref.NpiData.Domain.Types;

/// <summary>The status of a HRSA shortage designation. Withdrawn designations are not imported. Stored in <c>shortage_area.status</c>.</summary>
public enum HpsaStatusConstants
{
    /// <summary>Currently designated.</summary>
    [Display(Name = "Designated")]
    [Description("Currently designated.")]
    Designated = 1,

    /// <summary>Proposed for withdrawal by HRSA.</summary>
    [Display(Name = "Proposed for withdrawal")]
    [Description("Proposed for withdrawal.")]
    ProposedForWithdrawal = 2,
}
