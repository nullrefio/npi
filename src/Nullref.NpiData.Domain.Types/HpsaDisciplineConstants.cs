namespace Nullref.NpiData.Domain.Types;

/// <summary>The discipline of a HRSA Health Professional Shortage Area designation. Stored in <c>shortage_area.discipline</c>.</summary>
public enum HpsaDisciplineConstants
{
    /// <summary>A primary care shortage designation.</summary>
    [Display(Name = "Primary care")]
    [Description("A primary care shortage designation.")]
    PrimaryCare = 1,

    /// <summary>A mental health shortage designation.</summary>
    [Display(Name = "Mental health")]
    [Description("A mental health shortage designation.")]
    MentalHealth = 2,

    /// <summary>A dental health shortage designation.</summary>
    [Display(Name = "Dental health")]
    [Description("A dental health shortage designation.")]
    Dental = 3,
}
