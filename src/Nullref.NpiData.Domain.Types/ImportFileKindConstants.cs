namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The kind of file an import run read. Stored in <c>import_run.file_kind</c>.
/// </summary>
public enum ImportFileKindConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>The NPPES monthly full replacement file.</summary>
    [Display(Name = "NPPES full file")]
    [Description("The NPPES monthly full replacement file.")]
    NppesFull = 1,

    /// <summary>An NPPES weekly incremental file.</summary>
    [Display(Name = "NPPES weekly file")]
    [Description("An NPPES weekly incremental file.")]
    NppesWeekly = 2,

    /// <summary>The NUCC health care provider taxonomy code set.</summary>
    [Display(Name = "NUCC taxonomy")]
    [Description("The NUCC health care provider taxonomy code set.")]
    NuccTaxonomy = 3,
}
