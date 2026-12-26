namespace Nullref.NpiData.Domain.Types;

/// <summary>Whether a core based statistical area is a metropolitan or a micropolitan area.</summary>
public enum CbsaMetroTypeConstants
{
    /// <summary>A metropolitan statistical area (an urban core of 50,000 people or more).</summary>
    [Display(Name = "Metro")]
    [Description("A metropolitan statistical area.")]
    Metro = 1,

    /// <summary>A micropolitan statistical area (an urban core of 10,000 to 49,999 people).</summary>
    [Display(Name = "Micro")]
    [Description("A micropolitan statistical area.")]
    Micro = 2,
}
