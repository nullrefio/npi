using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>The categories CMS lists the provider as eligible to order or refer for Medicare patients. Present only when the NPI is in the Order and Referring file.</summary>
[ReadOnly(true)]
public class MedicareOrderReferringModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool PartB { get; internal set; }

    [Required]
    public bool Dme { get; internal set; }

    [Required]
    public bool HomeHealth { get; internal set; }

    [Required]
    public bool PowerMobility { get; internal set; }

    [Required]
    public bool Hospice { get; internal set; }
}
