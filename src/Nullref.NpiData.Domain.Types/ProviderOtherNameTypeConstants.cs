namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The kind of other name NPPES holds for a provider (<c>Provider Other Last Name Type Code</c>).
/// Stored in <c>provider.other_name_type</c>.
/// </summary>
public enum ProviderOtherNameTypeConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>A former name (NPPES code 1).</summary>
    [Display(Name = "Former name")]
    [Description("A former name (NPPES code 1).")]
    FormerName = 1,

    /// <summary>A professional name (NPPES code 2).</summary>
    [Display(Name = "Professional name")]
    [Description("A professional name (NPPES code 2).")]
    ProfessionalName = 2,

    /// <summary>A doing-business-as name (NPPES code 3).</summary>
    [Display(Name = "Doing business as")]
    [Description("A doing-business-as name (NPPES code 3).")]
    DoingBusinessAs = 3,

    /// <summary>A former legal business name (NPPES code 4).</summary>
    [Display(Name = "Former legal business name")]
    [Description("A former legal business name (NPPES code 4).")]
    FormerLegalBusinessName = 4,

    /// <summary>Another name (NPPES code 5).</summary>
    [Display(Name = "Other")]
    [Description("Another name (NPPES code 5).")]
    Other = 5,
}
