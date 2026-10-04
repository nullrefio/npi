using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// What a state board's public file says about a licence NPPES lists for the provider. Only present for states whose board file is loaded (TX and
/// CA): <see cref="Found"/> false means "this number is not in that board's data", never "invalid" or "not licensed" (NPPES numbers are
/// self-reported and boards format numbers differently). The status, type and discipline text are the board's own words. Boards do not collect NPIs,
/// so the link is by licence state and normalised number only.
/// </summary>
[ReadOnly(true)]
public class StateLicenseModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseStateCode)]
    public string LicenseStateCode { get; internal set; } = string.Empty;

    /// <summary>The number NPPES lists, as written.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderTaxonomy.MaxLengthValues.LicenseNumber)]
    public string LicenseNumber { get; internal set; } = string.Empty;

    [Required]
    public bool Found { get; internal set; }

    [MaxLength(DbEntity.StateLicense.MaxLengthValues.Board)]
    public string? Board { get; internal set; }

    [MaxLength(DbEntity.StateLicense.MaxLengthValues.LicenseType)]
    public string? LicenseType { get; internal set; }

    /// <summary>As the board reports it, for example "Active".</summary>
    [MaxLength(DbEntity.StateLicense.MaxLengthValues.Status)]
    public string? Status { get; internal set; }

    public bool? IsCurrent { get; internal set; }

    [LocalDateRange]
    public LocalDate? IssueDate { get; internal set; }

    [LocalDateRange]
    public LocalDate? ExpirationDate { get; internal set; }

    /// <summary>Whether the board's file says there is a public disciplinary action; null when the board does not publish that.</summary>
    public bool? HasPublicDiscipline { get; internal set; }

    /// <summary>The board's own text, never paraphrased.</summary>
    [MaxLength(DbEntity.StateLicense.MaxLengthValues.DisciplineSummary)]
    public string? DisciplineSummary { get; internal set; }
}
