using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Models;

public class ImportRunListQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public ImportRunListQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    public List<ImportRunStatusConstants>? StatusFilter { get; set; }

    public List<ImportFileKindConstants>? FileKindFilter { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);
    }
}

/// <summary>One importer run over one file: what it read and what it changed.</summary>
[ReadOnly(true)]
public class ImportRunListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.ImportRun.Id))]
    public Guid ImportRunId { get; internal set; }

    [Required]
    [Sortable]
    [MaxLength(DbEntity.ImportRun.MaxLengthValues.FileName)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(ImportFileKindConstants))]
    public ImportFileKindConstants FileKind { get; internal set; }

    [Required]
    public long FileSizeBytes { get; internal set; }

    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.ImportRun.StartedTimestamp))]
    [LocalDateTimeRange]
    public LocalDateTime StartedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? FinishedTimestamp { get; internal set; }

    [Required]
    [Sortable]
    [EnumDataType(typeof(ImportRunStatusConstants))]
    public ImportRunStatusConstants Status { get; internal set; }

    [Required]
    public int RowsRead { get; internal set; }

    [Required]
    public int Inserted { get; internal set; }

    [Required]
    public int Updated { get; internal set; }

    [Required]
    public int Unchanged { get; internal set; }

    [Required]
    public int Rejected { get; internal set; }

    /// <summary>Providers in the registry when the run finished. 0 for runs that do not load providers or predate the count.</summary>
    [Required]
    public int TotalProviders { get; internal set; }

    [Required]
    public int IndividualCount { get; internal set; }

    [Required]
    public int OrganizationCount { get; internal set; }

    /// <summary>Enrichment sources: rows whose NPI is not in the registry. They were skipped. 0 for NPPES runs.</summary>
    [Required]
    public int Unmatched { get; internal set; }

    /// <summary>The date the publisher states for the file (for example the LEIE month). Null when the file states none.</summary>
    [LocalDateRange]
    public LocalDate? SourceAsOfDate { get; internal set; }

    /// <summary>For yearly datasets, the data year.</summary>
    public int? SourceDataYear { get; internal set; }

    /// <summary>Where the file came from.</summary>
    [MaxLength(DbEntity.ImportRun.MaxLengthValues.SourceUrl)]
    public string? SourceUrl { get; internal set; }

    [MaxLength(ModelMaxLengthValues.ImportRunMessage)]
    public string? Message { get; internal set; }
}

/// <summary>An import run with the rows it rejected (at most 1,000 are kept per run).</summary>
[ReadOnly(true)]
public class ImportRunModel : ImportRunListModel
{
    [Required]
    public List<ImportRunErrorModel> Errors { get; internal set; } = [];
}

[ReadOnly(true)]
public class ImportRunErrorModel : AbstractValidatableModel, IModel
{
    [Required]
    public int RowNumber { get; internal set; }

    [MaxLength(DbEntity.ImportRunError.MaxLengthValues.Npi)]
    public string? Npi { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ImportRunError.MaxLengthValues.Message)]
    public string Message { get; internal set; } = string.Empty;
}

/// <summary>
/// What one state Medicaid exclusion list currently holds, for the About page's coverage table. Counts are the rows matched to a provider by exact NPI
/// (rows with no provider in the registry are not stored); a state with no row here is not loaded.
/// </summary>
[ReadOnly(true)]
public class StateExclusionCoverageModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ProviderStateMedicaidExclusion.MaxLengthValues.StateCode)]
    public string StateCode { get; internal set; } = string.Empty;

    /// <summary>The list's name as the state writes it.</summary>
    [Required]
    [MaxLength(DbEntity.ProviderStateMedicaidExclusion.MaxLengthValues.ListName)]
    public string ListName { get; internal set; } = string.Empty;

    /// <summary>Listings stored (one provider can have several).</summary>
    [Required]
    public int Listings { get; internal set; }

    [Required]
    public int Providers { get; internal set; }

    /// <summary>When the list was last loaded.</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime LoadedTimestamp { get; internal set; }
}
