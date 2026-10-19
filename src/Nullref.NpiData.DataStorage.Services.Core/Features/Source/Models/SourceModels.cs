using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Source.Models;

/// <summary>
/// One data source of the platform: who publishes it, what it can and cannot say, how it is matched, how often it is refreshed, and the state of the last load.
/// Everything here describes the source and the load, never a provider.
/// </summary>
[ReadOnly(true)]
public class SourceModel : AbstractValidatableModel, IModel
{
    /// <summary>The source's name as the importer and <c>import-run</c> know it.</summary>
    [Required]
    [EnumDataType(typeof(ImportFileKindConstants))]
    public ImportFileKindConstants Kind { get; internal set; }

    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.Publisher)]
    public string Publisher { get; internal set; } = string.Empty;

    /// <summary>The family of sources it belongs to (the same groups the home page shows).</summary>
    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.GroupTitle)]
    public string Group { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(SourceKeyConstants))]
    public SourceKeyConstants KeyedBy { get; internal set; }

    /// <summary>How often the publisher refreshes the data, and how often it is loaded here, in plain words.</summary>
    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.UpdateSchedule)]
    public string UpdateSchedule { get; internal set; } = string.Empty;

    /// <summary>What the data can and cannot say.</summary>
    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.Coverage)]
    public string Coverage { get; internal set; } = string.Empty;

    /// <summary>Where the data comes from. Null for a source with no public page (the ZIP code locations).</summary>
    [MaxLength(SourceCatalog.MaxLengthValues.OfficialUrl)]
    public string? OfficialUrl { get; internal set; }

    /// <summary>
    /// Fresh, Stale or Missing for a monitored source (see <see cref="CadenceHours"/>); Unknown when the source is not monitored.
    /// Missing means monitored but never loaded.
    /// </summary>
    [Required]
    [EnumDataType(typeof(SourceFreshnessConstants))]
    public SourceFreshnessConstants State { get; internal set; }

    /// <summary>How often the source is expected to load, in hours. Null when it is not monitored (the <c>SourceCadence</c> setting says <c>off</c> or leaves it out).</summary>
    public int? CadenceHours { get; internal set; }

    /// <summary>When the source last loaded successfully. Null when it never has.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? LastLoadedTimestamp { get; internal set; }

    /// <summary>When the next load is due; past this the source is stale. Null when it is not monitored or never loaded.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? DueByTimestamp { get; internal set; }

    /// <summary>The date the publisher states for the file that was loaded, when it states one.</summary>
    [LocalDateRange]
    public LocalDate? SourceAsOfDate { get; internal set; }

    /// <summary>For a yearly dataset, the data year of the last load.</summary>
    public int? SourceDataYear { get; internal set; }

    /// <summary>Rows read from the last loaded file. Null when the source never loaded.</summary>
    public int? RowsRead { get; internal set; }

    /// <summary>Rows of the last loaded file that were not stored because they were malformed.</summary>
    public int? Rejected { get; internal set; }

    /// <summary>Rows whose NPI is not in the registry, so they were skipped. Null for a source that is not matched by NPI.</summary>
    public int? Unmatched { get; internal set; }

    /// <summary>
    /// Share of the readable rows of the last load that were matched to a provider: 1 minus unmatched over (rows read minus rejected). Null for a source that is not matched by NPI,
    /// or that never loaded. A low share can be the file (it lists people who do not hold an NPI) or a changed layout; the catalog does not say which.
    /// </summary>
    [Range(0, 1)]
    public double? MatchedShare { get; internal set; }
}

/// <summary>A family of sources, with what the family adds to a provider's profile in plain words.</summary>
[ReadOnly(true)]
public class SourceGroupModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.GroupTitle)]
    public string Title { get; internal set; } = string.Empty;

    /// <summary>The value to the person looking: what question this family of data answers.</summary>
    [Required]
    [MaxLength(SourceCatalog.MaxLengthValues.GroupValue)]
    public string Value { get; internal set; } = string.Empty;

    [Required]
    public List<SourceModel> Sources { get; internal set; } = [];
}

/// <summary>Every source, grouped, with a summary of how many are current. Describes the data, never a provider.</summary>
[ReadOnly(true)]
public class SourceCatalogModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime CheckedTimestamp { get; internal set; }

    /// <summary>Sources in the catalog.</summary>
    [Required]
    public int SourceCount { get; internal set; }

    /// <summary>Sources that have loaded at least once.</summary>
    [Required]
    public int LoadedCount { get; internal set; }

    /// <summary>Monitored sources within their cadence.</summary>
    [Required]
    public int FreshCount { get; internal set; }

    /// <summary>Monitored sources past their cadence.</summary>
    [Required]
    public int StaleCount { get; internal set; }

    [Required]
    public List<SourceGroupModel> Groups { get; internal set; } = [];
}
