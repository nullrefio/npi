using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// An entry of the SAM.gov Exclusions public extract that names the provider's NPI (exact NPI only; the extract's NPI column is filled on about one row in nine).
/// The wording of every field is SAM's, not ours: the record states that the NPI appears on the list, never why a person should or should not be trusted.
/// A listing the extract repeats under several SAM numbers is shown once.
/// </summary>
[ReadOnly(true)]
public class SamExclusionModel : AbstractValidatableModel, IModel
{
    /// <summary>SAM's record number (a GUID), for finding the entry on SAM.gov.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderSamExclusion.MaxLengthValues.SamNumber)]
    public string SamNumber { get; internal set; } = string.Empty;

    /// <summary>Individual, Firm, Special Entity Designation or Vessel, as SAM lists it.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderSamExclusion.MaxLengthValues.Classification)]
    public string Classification { get; internal set; } = string.Empty;

    /// <summary>For example Reciprocal. As SAM lists it.</summary>
    [MaxLength(DbEntity.ProviderSamExclusion.MaxLengthValues.Listed)]
    public string? ExclusionProgram { get; internal set; }

    /// <summary>For example Prohibition/Restriction. As SAM lists it, never paraphrased.</summary>
    [MaxLength(DbEntity.ProviderSamExclusion.MaxLengthValues.Listed)]
    public string? ExclusionType { get; internal set; }

    /// <summary>The excluding agency's short name (HHS, OPM, ...). Null when SAM leaves it empty.</summary>
    [MaxLength(DbEntity.ProviderSamExclusion.MaxLengthValues.Listed)]
    public string? ExcludingAgency { get; internal set; }

    [LocalDateRange]
    public LocalDate? ActiveDate { get; internal set; }

    /// <summary>Null when the entry has no end (<see cref="IsIndefinite"/>) or SAM gives no date.</summary>
    [LocalDateRange]
    public LocalDate? TerminationDate { get; internal set; }

    /// <summary>True when SAM prints <c>Indefinite</c> as the termination date.</summary>
    [Required]
    public bool IsIndefinite { get; internal set; }

    [LocalDateRange]
    public LocalDate? CreatedInSamDate { get; internal set; }

    /// <summary>True when the entry has no termination date, or its termination date is today or later.</summary>
    [Required]
    public bool IsCurrent { get; internal set; }
}
