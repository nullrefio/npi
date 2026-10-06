namespace Nullref.NpiData.Domain.Types;

/// <summary>The layers of the shortage map: the three HRSA HPSA disciplines and the Medically Underserved Areas and Populations.</summary>
public enum ShortageMapLayerConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>HPSA primary care designations.</summary>
    [Display(Name = "Primary care")]
    [Description("HPSA primary care designations.")]
    PrimaryCare = 1,

    /// <summary>HPSA mental health designations.</summary>
    [Display(Name = "Mental health")]
    [Description("HPSA mental health designations.")]
    MentalHealth = 2,

    /// <summary>HPSA dental health designations.</summary>
    [Display(Name = "Dental health")]
    [Description("HPSA dental health designations.")]
    Dental = 3,

    /// <summary>HRSA Medically Underserved Areas and Populations (MUA/P).</summary>
    [Display(Name = "Medically underserved")]
    [Description("HRSA Medically Underserved Areas and Populations (MUA/P).")]
    MedicallyUnderserved = 4,
}
