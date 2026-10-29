using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;

/// <summary>
/// One detected change to a provider's public record. The text is built from the new values only. A change is a fact about a public
/// record at a point in time, never a judgment about the provider.
/// </summary>
[ReadOnly(true)]
public class ProviderChangeModel : AbstractValidatableModel, IModel
{
    /// <summary>The feed cursor: ever increasing. Pass the last one you processed as <c>afterSequence</c>.</summary>
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.ProviderChange.Sequence))]
    public long Sequence { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ProviderChange.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(ProviderChangeTypeConstants))]
    public ProviderChangeTypeConstants ChangeType { get; internal set; }

    /// <summary>The time the importer detected the change (UTC), not the date the source says it happened.</summary>
    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.ProviderChange.DetectedTimestamp))]
    [LocalDateTimeRange]
    public LocalDateTime DetectedTimestamp { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ProviderChange.MaxLengthValues.Summary)]
    public string Summary { get; internal set; } = string.Empty;

    /// <summary>Compact JSON of the changed fields as they were. Null when there was no earlier value.</summary>
    [MaxLength(DbEntity.ProviderChange.MaxLengthValues.Value)]
    public string? OldValue { get; internal set; }

    /// <summary>Compact JSON of the changed fields as they are now.</summary>
    [MaxLength(DbEntity.ProviderChange.MaxLengthValues.Value)]
    public string? NewValue { get; internal set; }
}

/// <summary>One page of the change feed. Ask for the next page with <see cref="NextAfterSequence"/>.</summary>
[ReadOnly(true)]
public class ProviderChangeFeedModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ProviderChangeModel> Items { get; internal set; } = [];

    /// <summary>Pass this as <c>afterSequence</c> to get the next page. With no items it is the cursor you sent, so polling is safe.</summary>
    [Required]
    public long NextAfterSequence { get; internal set; }

    /// <summary>True when more changes were waiting past this page.</summary>
    [Required]
    public bool HasMore { get; internal set; }

    /// <summary>Newest-first reads only: pass this as <c>beforeSequence</c> for the next, older page. Null when there is none, and always null in the default oldest-first feed.</summary>
    public long? NextBeforeSequence { get; internal set; }
}

/// <summary>The cursor feed of every change, oldest first, optionally narrowed by type and practice state.</summary>
public class ProviderChangeFeedQueryModel : IValidatableObject, IModel
{
    public const int DefaultLimit = 100;
    public const int MaxLimit = 1_000;
    public const int MaxFilterItems = 20;

    /// <summary>Return only changes with a larger sequence. 0 (the default) starts at the oldest kept change.</summary>
    [Required]
    public long AfterSequence { get; set; }

    /// <summary>
    /// Read the newest changes first instead (what the website's recent changes page does). Page with <c>beforeSequence</c>, taking
    /// <c>nextBeforeSequence</c> from each answer. Cannot be combined with <c>afterSequence</c>: a machine that follows the feed should read oldest first.
    /// </summary>
    [Required]
    public bool NewestFirst { get; set; }

    /// <summary>With <c>newestFirst</c>: only changes with a smaller sequence. Omit for the newest page.</summary>
    public long? BeforeSequence { get; set; }

    public List<ProviderChangeTypeConstants>? ChangeTypeFilter { get; set; }

    /// <summary>Two letter practice-state codes. A change is included when the provider's practice address is in one of them.</summary>
    public List<string>? StateFilter { get; set; }

    [Required]
    public int Limit { get; set; } = DefaultLimit;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        foreach (var result in ProviderChangeValidation.Common(AfterSequence, Limit, ChangeTypeFilter, StateFilter))
            yield return result;

        if (NewestFirst && AfterSequence != 0)
            yield return new ValidationResult("newestFirst pages with beforeSequence; afterSequence cannot be used with it.", [nameof(AfterSequence)]);

        if (!NewestFirst && BeforeSequence is not null)
            yield return new ValidationResult("beforeSequence needs newestFirst=true.", [nameof(BeforeSequence)]);

        if (BeforeSequence is < 1)
            yield return new ValidationResult("beforeSequence must be 1 or more.", [nameof(BeforeSequence)]);
    }
}

/// <summary>The watch-list call: the changes for a list of NPIs, with the same cursor as the feed.</summary>
public class ProviderChangeWatchQueryModel : IValidatableObject, IModel
{
    /// <summary>The most NPIs one call takes (plan W-D4).</summary>
    public const int MaxNpis = 5_000;

    /// <summary>The NPIs to watch. Each is 10 digits with a valid check digit.</summary>
    [Required]
    public List<string> Npis { get; set; } = [];

    [Required]
    public long AfterSequence { get; set; }

    /// <summary>Return only changes detected on or after this date (UTC). Combine with <c>AfterSequence</c> to resume.</summary>
    [LocalDateRange]
    public LocalDate? Since { get; set; }

    public List<ProviderChangeTypeConstants>? ChangeTypeFilter { get; set; }

    [Required]
    public int Limit { get; set; } = ProviderChangeFeedQueryModel.DefaultLimit;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Npis.Count == 0)
            yield return new ValidationResult("Give at least one NPI.", [nameof(Npis)]);

        if (Npis.Count > MaxNpis)
            yield return new ValidationResult($"No more than {MaxNpis:N0} NPIs can be sent at once. Send a longer roster in batches.", [nameof(Npis)]);

        if (Npis.Any(x => !NpiValidator.IsValid(x?.Trim())))
            yield return new ValidationResult("Every NPI must be 10 digits with a valid check digit.", [nameof(Npis)]);

        foreach (var result in ProviderChangeValidation.Common(AfterSequence, Limit, ChangeTypeFilter, null))
            yield return result;
    }
}

/// <summary>One provider's change history, newest first, with the standard paging.</summary>
public class ProviderChangeHistoryQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public ProviderChangeHistoryQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);
    }
}

internal static class ProviderChangeValidation
{
    internal static IEnumerable<ValidationResult> Common(long afterSequence, int limit, List<ProviderChangeTypeConstants>? types, List<string>? states)
    {
        if (afterSequence < 0)
            yield return new ValidationResult("afterSequence cannot be negative.", [nameof(ProviderChangeFeedQueryModel.AfterSequence)]);

        if (limit < 1 || limit > ProviderChangeFeedQueryModel.MaxLimit)
            yield return new ValidationResult($"The limit must be between 1 and {ProviderChangeFeedQueryModel.MaxLimit:N0}.", [nameof(ProviderChangeFeedQueryModel.Limit)]);

        if (types is { Count: > ProviderChangeFeedQueryModel.MaxFilterItems })
            yield return new ValidationResult($"No more than {ProviderChangeFeedQueryModel.MaxFilterItems} change types.", [nameof(ProviderChangeFeedQueryModel.ChangeTypeFilter)]);

        if (types is not null && types.Any(x => !Enum.IsDefined(x) || x == ProviderChangeTypeConstants.Unknown))
            yield return new ValidationResult("Unknown change type.", [nameof(ProviderChangeFeedQueryModel.ChangeTypeFilter)]);

        if (states is { Count: > ProviderChangeFeedQueryModel.MaxFilterItems })
            yield return new ValidationResult($"No more than {ProviderChangeFeedQueryModel.MaxFilterItems} states.", [nameof(ProviderChangeFeedQueryModel.StateFilter)]);

        if (states is not null && states.Any(x => x is null || x.Trim().Length != 2 || !x.Trim().All(char.IsAsciiLetter)))
            yield return new ValidationResult("A state is a two letter code.", [nameof(ProviderChangeFeedQueryModel.StateFilter)]);
    }
}

/// <summary>The detected changes of one week, in three groups.</summary>
[ReadOnly(true)]
public class ProviderChangeWeekModel : AbstractValidatableModel, IModel
{
    /// <summary>The Monday of the week.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    /// <summary>New, deactivated and reactivated NPIs, and changes to names, addresses, taxonomies and credentials.</summary>
    [Required]
    public int Registry { get; internal set; }

    /// <summary>Medicare revocations, opt-outs and pending enrollments.</summary>
    [Required]
    public int Medicare { get; internal set; }

    /// <summary>Exclusions added or removed and license status changes.</summary>
    [Required]
    public int ExclusionsAndLicenses { get; internal set; }
}

/// <summary>The last 26 complete weeks of detected changes. <see cref="HasRows"/> is false until the weekly feed has produced its first change.</summary>
[ReadOnly(true)]
public class ProviderChangeWeeklyModel : AbstractValidatableModel, IModel
{
    [Required]
    public bool HasRows { get; internal set; }

    public List<ProviderChangeWeekModel> Weeks { get; internal set; } = [];

    /// <summary>When the newest change was detected; null with no rows.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? LatestDetected { get; internal set; }
}
