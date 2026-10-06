namespace Nullref.NpiData.Domain.Types;

/// <summary>The kind of HRSA Medically Underserved Area or Population designation. Stored in <c>underserved_area.designation_type</c>.</summary>
public enum MuaDesignationConstants
{
    /// <summary>Not stated or not recognised.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated or not recognised.")]
    Unknown = 0,

    /// <summary>A Medically Underserved Area (a geographic area).</summary>
    [Display(Name = "Medically Underserved Area")]
    [Description("A Medically Underserved Area (a geographic area).")]
    Mua = 1,

    /// <summary>A Medically Underserved Population (a population group).</summary>
    [Display(Name = "Medically Underserved Population")]
    [Description("A Medically Underserved Population (a population group).")]
    Mup = 2,

    /// <summary>An MUP designated by exception (Secretary's exceptional designation).</summary>
    [Display(Name = "Exceptional MUP")]
    [Description("A Medically Underserved Population designated by exception.")]
    ExceptionalMup = 3,

    /// <summary>An MUP designated on a Governor's recommendation.</summary>
    [Display(Name = "Governor's MUP")]
    [Description("A Medically Underserved Population designated on a Governor's recommendation.")]
    GovernorsMup = 4,

    /// <summary>An MUA designated on a Governor's recommendation (HRSA code MUA-GE).</summary>
    [Display(Name = "Governor's MUA")]
    [Description("A Medically Underserved Area designated on a Governor's recommendation.")]
    GovernorsMua = 5,
}
