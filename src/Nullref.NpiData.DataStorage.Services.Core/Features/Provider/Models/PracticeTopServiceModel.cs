using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>One of the provider's ten most frequent Medicare services, ranked by number of services.</summary>
[ReadOnly(true)]
public class PracticeTopServiceModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Rank { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ProviderTopService.MaxLengthValues.HcpcsCode)]
    public string HcpcsCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.ProviderTopService.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    public long? Services { get; internal set; }

    /// <summary>Null when the code is billed at more than one place of service (the counts cannot be added) or CMS suppressed it.</summary>
    public int? Beneficiaries { get; internal set; }

    /// <summary>What Medicare's fee schedule pays for the code in the locality of this provider's practice ZIP code (plan W6); null when the code is not priced there or the ZIP code maps to no locality. An allowed amount, not what the provider charges.</summary>
    public FeeScheduleProviderRateModel? MedicareRate { get; internal set; }
}
