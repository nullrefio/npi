using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// An entry of a state Medicaid agency's published exclusion, suspension or termination list that names the provider's NPI (exact NPI only; only the states whose
/// lists are loaded are covered). The wording is the state's, not ours: the record states that the NPI appears on the list, never why.
/// </summary>
[ReadOnly(true)]
public class StateMedicaidExclusionModel : AbstractValidatableModel, IModel
{
    /// <summary>Two letter state code, for example <c>NY</c>.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderStateMedicaidExclusion.MaxLengthValues.StateCode)]
    public string StateCode { get; internal set; } = string.Empty;

    /// <summary>The list as the state names it.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderStateMedicaidExclusion.MaxLengthValues.ListName)]
    public string ListName { get; internal set; } = string.Empty;

    /// <summary>The action or reason as the state lists it (a sanction type, a reason text or a short code). Null when the list gives none.</summary>
    [MaxLength(DbEntity.ProviderStateMedicaidExclusion.MaxLengthValues.ActionText)]
    public string? ActionText { get; internal set; }

    [LocalDateRange]
    public LocalDate? EffectiveDate { get; internal set; }

    /// <summary>The end of a fixed term; null for Permanent or Indefinite, or when the list gives none.</summary>
    [LocalDateRange]
    public LocalDate? EndDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? ReinstatementDate { get; internal set; }

    /// <summary>True when the list states no reinstatement and the term, if it has an end, has not ended.</summary>
    [Required]
    public bool IsCurrent { get; internal set; }
}
