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
