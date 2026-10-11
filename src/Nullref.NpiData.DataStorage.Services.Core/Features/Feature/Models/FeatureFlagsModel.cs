using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;

/// <summary>Which built-but-unreleased features are switched on (plan W-D8). The website reads this to decide what to show.</summary>
[ReadOnly(true)]
public class FeatureFlagsModel : AbstractValidatableModel, IModel
{
    /// <summary>The bulk verify upload (W4.1).</summary>
    [Required]
    public bool BulkVerify { get; internal set; }

    /// <summary>The public HHS-OIG exclusion notice on the provider page.</summary>
    [Required]
    public bool ExclusionBanner { get; internal set; }
}
