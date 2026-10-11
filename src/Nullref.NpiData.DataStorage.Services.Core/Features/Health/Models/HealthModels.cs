using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Health.Models;

/// <summary>
/// The state of the platform: whether the database answers and whether every monitored source has loaded within its
/// cadence. For uptime checks and the operator; carries no provider data.
/// </summary>
[ReadOnly(true)]
public class HealthModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(HealthStatusConstants))]
    public HealthStatusConstants Status { get; internal set; }

    [Required]
    public bool DatabaseReachable { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime CheckedTimestamp { get; internal set; }

    /// <summary>Every monitored source (the <c>SourceCadence</c> setting), by source name. Empty when the database cannot be reached.</summary>
    [Required]
    public List<HealthSourceModel> Sources { get; internal set; } = [];
}

/// <summary>One monitored source: when it last loaded and whether that is within its cadence.</summary>
[ReadOnly(true)]
public class HealthSourceModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ImportFileKindConstants))]
    public ImportFileKindConstants FileKind { get; internal set; }

    [Required]
    [EnumDataType(typeof(SourceFreshnessConstants))]
    public SourceFreshnessConstants State { get; internal set; }

    /// <summary>How often the source is expected to load, in hours.</summary>
    [Required]
    public int CadenceHours { get; internal set; }

    /// <summary>When the source last loaded successfully. Null when it never has.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? LastSucceededTimestamp { get; internal set; }

    /// <summary>When the next load is due; past this the source is stale. Null when it never loaded.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? DueByTimestamp { get; internal set; }
}
