using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// An entry on the HHS-OIG List of Excluded Individuals/Entities, linked by exact NPI. The wording of every field is OIG's, not ours:
/// the record states that the NPI is listed, never why a person should or should not be trusted.
/// </summary>
[ReadOnly(true)]
public class ProviderExclusionModel : AbstractValidatableModel, IModel
{
    /// <summary>The OIG authority code, for example <c>1128b4</c>.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderExclusion.MaxLengthValues.ExclusionTypeCode)]
    public string ExclusionTypeCode { get; internal set; } = string.Empty;

    /// <summary>Plain text for the code, for example "1128(b)(4): licence revocation, suspension or surrender". The code itself when OIG uses one we have no text for.</summary>
    [Required]
    [MaxLength(200)]
    public string ExclusionTypeText { get; internal set; } = string.Empty;

    [Required]
    [LocalDateRange]
    public LocalDate ExclusionDate { get; internal set; }

    /// <summary>Set when OIG has reinstated the provider; the exclusion is then no longer in effect.</summary>
    [LocalDateRange]
    public LocalDate? ReinstatementDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? WaiverDate { get; internal set; }

    [MaxLength(DbEntity.ProviderExclusion.MaxLengthValues.WaiverState)]
    public string? WaiverState { get; internal set; }

    [MaxLength(DbEntity.ProviderExclusion.MaxLengthValues.Listed)]
    public string? ListedGeneral { get; internal set; }

    [MaxLength(DbEntity.ProviderExclusion.MaxLengthValues.Listed)]
    public string? ListedSpecialty { get; internal set; }

    /// <summary>True when OIG lists no reinstatement date, i.e. the exclusion is in effect.</summary>
    [Required]
    public bool IsCurrent { get; internal set; }
}
