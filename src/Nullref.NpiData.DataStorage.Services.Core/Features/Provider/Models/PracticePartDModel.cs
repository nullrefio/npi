using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>Medicare Part D prescribing totals for one data year (CMS Part D by Provider file). A null count is one CMS suppressed because it was under 11.</summary>
[ReadOnly(true)]
public class PracticePartDModel : AbstractValidatableModel, IModel
{
    [Required]
    public int DataYear { get; internal set; }

    public int? Claims { get; internal set; }

    public int? Beneficiaries { get; internal set; }
}
