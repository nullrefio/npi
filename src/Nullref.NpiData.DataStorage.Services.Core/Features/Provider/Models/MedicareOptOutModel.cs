using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>A Medicare opt-out affidavit period. Names and addresses from the file are never stored.</summary>
[ReadOnly(true)]
public class MedicareOptOutModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate EffectiveDate { get; internal set; }

    /// <summary>Null when the file gives no end date (the period is then treated as open-ended).</summary>
    [LocalDateRange]
    public LocalDate? EndDate { get; internal set; }

    [MaxLength(DbEntity.ProviderOptOut.MaxLengthValues.Specialty)]
    public string? Specialty { get; internal set; }

    /// <summary>True when today is on or after the effective date and not after the end date.</summary>
    [Required]
    public bool IsCurrent { get; internal set; }
}
