namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The provider sex published by NPPES (<c>Provider Sex Code</c>). Stored in <c>provider.sex</c>.
/// </summary>
public enum ProviderSexConstants
{
    /// <summary>Unknown or not published (NPPES U or blank).</summary>
    [Display(Name = "Unknown")]
    [Description("Unknown or not published (NPPES U or blank).")]
    Unknown = 0,

    /// <summary>Male (NPPES M).</summary>
    [Display(Name = "Male")]
    [Description("Male (NPPES M).")]
    Male = 1,

    /// <summary>Female (NPPES F).</summary>
    [Display(Name = "Female")]
    [Description("Female (NPPES F).")]
    Female = 2,

    /// <summary>Not specified (NPPES X).</summary>
    [Display(Name = "Not specified")]
    [Description("Not specified (NPPES X).")]
    NotSpecified = 3,
}
