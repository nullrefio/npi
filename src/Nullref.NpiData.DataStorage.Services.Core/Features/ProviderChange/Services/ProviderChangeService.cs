using NodaTime;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Services;

public interface IProviderChangeService
{
    /// <summary>The cursor feed of every change.</summary>
    [QueryMethod("Feed")]
    Task<ProviderChangeFeedModel> Get(ProviderChangeFeedQueryModel query);

    /// <summary>The changes for a list of NPIs (the watch list).</summary>
    [QueryMethod("Watch")]
    Task<ProviderChangeFeedModel> Get(ProviderChangeWatchQueryModel query);

    /// <summary>One provider's change history, newest first.</summary>
    [QueryMethod("History")]
    Task<PaginatedResponseModel<ProviderChangeModel>> Get(string npi, ProviderChangeHistoryQueryModel query);

    /// <summary>The number of detected changes per week for the last 26 complete weeks, in three groups (registry, Medicare, exclusions and licenses).</summary>
    [QueryMethod("Weekly")]
    Task<ProviderChangeWeeklyModel> GetWeekly();
}

/// <summary>
/// Reads the append-only <c>provider_change</c> table (plan W3). The feed pages by <c>Sequence &gt; after</c>, not by offset: offset paging over a
/// table that grows between reads skips or repeats rows. Everything is a query; only the importers write.
/// </summary>
[ScopedLifetime]
public class ProviderChangeService : ServiceBase, IProviderChangeService
{
    public ProviderChangeService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    internal const int WeeklyWeeks = 26;

    /// <summary>The chart group of a change type: the registry record itself, Medicare enrollment status, or exclusions and license status.</summary>
    internal static int WeeklyGroup(ProviderChangeTypeConstants type) => type switch
    {
        ProviderChangeTypeConstants.MedicareRevoked or ProviderChangeTypeConstants.MedicareOptOutStarted or ProviderChangeTypeConstants.MedicareOptOutEnded
            or ProviderChangeTypeConstants.PendingEnrollmentAdded or ProviderChangeTypeConstants.PendingEnrollmentCleared => 1,
        ProviderChangeTypeConstants.ExclusionAdded or ProviderChangeTypeConstants.ExclusionRemoved or ProviderChangeTypeConstants.LicenseStatusChanged => 2,
        _ => 0,
    };

    public async Task<ProviderChangeWeeklyModel> GetWeekly()
    {
        var today = _dateService.CurrentDate;
        var thisMonday = new DateTime(today.Year, today.Month, today.Day, 0, 0, 0, DateTimeKind.Utc);
        thisMonday = thisMonday.AddDays(-(((int)thisMonday.DayOfWeek + 6) % 7));
        var first = thisMonday.AddDays(-7 * WeeklyWeeks);
        var latest = await _context.ProviderChange.AsNoTracking().OrderByDescending(x => x.Sequence).Select(x => (DateTime?)x.DetectedTimestamp).FirstOrDefaultAsync();
        var key = $"provider-change-weekly:{first:yyyyMMdd}:{latest?.Ticks}";
        if (_localCache.TryGet(key, out ProviderChangeWeeklyModel? cached) && cached is not null)
        {
            return cached;
        }

        var model = new ProviderChangeWeeklyModel { HasRows = latest is not null };
        if (latest is not null)
        {
            var days = await _context.ProviderChange.AsNoTracking()
                .Where(x => x.DetectedTimestamp >= first && x.DetectedTimestamp < thisMonday)
                .GroupBy(x => new { x.ChangeType, Day = x.DetectedTimestamp.Date })
                .Select(g => new { g.Key.ChangeType, g.Key.Day, Count = g.Count() })
                .ToListAsync();
            var weeks = new List<ProviderChangeWeekModel>(WeeklyWeeks);
            for (var week = first; week < thisMonday; week = week.AddDays(7))
            {
                var inWeek = days.Where(x => x.Day >= week && x.Day < week.AddDays(7)).ToList();
                weeks.Add(new ProviderChangeWeekModel
                {
                    WeekStart = new LocalDate(week.Year, week.Month, week.Day),
                    Registry = inWeek.Where(x => WeeklyGroup(x.ChangeType) == 0).Sum(x => x.Count),
                    Medicare = inWeek.Where(x => WeeklyGroup(x.ChangeType) == 1).Sum(x => x.Count),
                    ExclusionsAndLicenses = inWeek.Where(x => WeeklyGroup(x.ChangeType) == 2).Sum(x => x.Count),
                });
            }

            model.Weeks = weeks;
            model.LatestDetected = latest.Value.ToLocalDateTime();
        }

        _localCache.GetOrAdd(key, model, TimeSpan.FromHours(1));
        return model;
    }

    public async Task<ProviderChangeFeedModel> Get(ProviderChangeFeedQueryModel query)
    {
        query.Validate();
        var db = _context.Database;
        var source = _context.ProviderChange.AsNoTracking()
            .WhereAnyMatch(query.ChangeTypeFilter, x => x.ChangeType);
        source = query.NewestFirst
            ? source.Where(x => query.BeforeSequence == null || x.Sequence < query.BeforeSequence)
            : source.Where(x => x.Sequence > query.AfterSequence);

        if (query.StateFilter is { Count: > 0 })
        {
            var states = query.StateFilter.Select(x => x.Trim()).ToList();
            var predicate = DbExtensions.AnyEqualCiPredicate<DbEntity.ProviderChange>(db, states, x => x.Provider.PracticeState);
            if (predicate is not null)
            {
                source = source.Where(predicate);
            }
        }

        return query.NewestFirst
            ? await PageNewestFirst(source, query.Limit)
            : await Page(source, query.AfterSequence, query.Limit);
    }

    public async Task<ProviderChangeFeedModel> Get(ProviderChangeWatchQueryModel query)
    {
        query.Validate();
        var npis = query.Npis.Select(x => x.Trim()).Distinct(StringComparer.Ordinal).ToList();
        var source = _context.ProviderChange.AsNoTracking()
            .Where(x => npis.Contains(x.Npi) && x.Sequence > query.AfterSequence)
            .WhereAnyMatch(query.ChangeTypeFilter, x => x.ChangeType);

        if (query.Since is { } since)
        {
            var from = DateTime.SpecifyKind(since.ToDateTimeUnspecified(), DateTimeKind.Utc);
            source = source.Where(x => x.DetectedTimestamp >= from);
        }

        return await Page(source, query.AfterSequence, query.Limit);
    }

    public async Task<PaginatedResponseModel<ProviderChangeModel>> Get(string npi, ProviderChangeHistoryQueryModel query)
    {
        query.Validate();
        npi = npi?.Trim() ?? string.Empty;
        if (!NpiValidator.IsValid(npi))
        {
            throw new RequestValidationException(nameof(npi), "The NPI must be 10 digits with a valid check digit.");
        }

        var lambda = _context.ProviderChange.AsNoTracking().Where(x => x.Npi == npi);
        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);
        return await lambda
            .Mapper(query, x => x.ToModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    private static async Task<ProviderChangeFeedModel> PageNewestFirst(IQueryable<DbEntity.ProviderChange> source, int limit)
    {
        var rows = await source.OrderByDescending(x => x.Sequence).Take(limit + 1).ToListAsync();
        var hasMore = rows.Count > limit;
        var items = rows.Take(limit).Select(x => x.ToModel()).ToList();
        return new ProviderChangeFeedModel
        {
            Items = items,
            NextAfterSequence = 0,
            HasMore = hasMore,
            NextBeforeSequence = hasMore ? items[^1].Sequence : null,
        };
    }

    /// <summary>Takes one row more than asked for to learn whether another page waits, so the caller never makes an empty trailing request.</summary>
    private static async Task<ProviderChangeFeedModel> Page(IQueryable<DbEntity.ProviderChange> source, long after, int limit)
    {
        var rows = await source.OrderBy(x => x.Sequence).Take(limit + 1).ToListAsync();
        var hasMore = rows.Count > limit;
        var items = rows.Take(limit).Select(x => x.ToModel()).ToList();
        return new ProviderChangeFeedModel
        {
            Items = items,
            NextAfterSequence = items.Count == 0 ? after : items[^1].Sequence,
            HasMore = hasMore,
        };
    }
}
