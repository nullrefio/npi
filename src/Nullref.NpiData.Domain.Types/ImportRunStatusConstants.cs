namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Where an import run is. Stored in <c>import_run.status</c>.
/// </summary>
public enum ImportRunStatusConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>The import is in progress.</summary>
    [Display(Name = "Running")]
    [Description("The import is in progress.")]
    Running = 1,

    /// <summary>The import finished.</summary>
    [Display(Name = "Succeeded")]
    [Description("The import finished.")]
    Succeeded = 2,

    /// <summary>The import stopped with an error.</summary>
    [Display(Name = "Failed")]
    [Description("The import stopped with an error.")]
    Failed = 3,
}
