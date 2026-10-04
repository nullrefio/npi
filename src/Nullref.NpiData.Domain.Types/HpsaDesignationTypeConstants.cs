namespace Nullref.NpiData.Domain.Types;

/// <summary>What a HRSA shortage designation covers. Stored in <c>shortage_area.designation_type</c>.</summary>
public enum HpsaDesignationTypeConstants
{
    /// <summary>A whole geographic area (a county or part of one).</summary>
    [Display(Name = "Geographic")]
    [Description("A geographic area.")]
    Geographic = 1,

    /// <summary>A population group within an area, for example low income residents.</summary>
    [Display(Name = "Population group")]
    [Description("A population group within an area.")]
    Population = 2,

    /// <summary>A single facility (a clinic, a correctional institution). Not linked to providers.</summary>
    [Display(Name = "Facility")]
    [Description("A single facility.")]
    Facility = 3,
}
