using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>Medicare fee-for-service totals for one data year (CMS by Provider file). A null count is one CMS suppressed because it was under 11.</summary>
[ReadOnly(true)]
public class PracticeMedicareModel : AbstractValidatableModel, IModel
{
    [Required]
    public int DataYear { get; internal set; }

    public int? Beneficiaries { get; internal set; }

    public long? Services { get; internal set; }

    /// <summary>Whole US dollars Medicare paid.</summary>
    public long? PaymentDollars { get; internal set; }
}
