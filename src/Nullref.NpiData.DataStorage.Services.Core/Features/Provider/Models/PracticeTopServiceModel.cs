using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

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
}
