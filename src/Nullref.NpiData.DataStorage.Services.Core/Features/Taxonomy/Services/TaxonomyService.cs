using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;

public interface ITaxonomyService
{
    [QueryMethod]
    Task<PaginatedResponseModel<TaxonomyListModel>> Get(TaxonomyListQueryModel query);

    /// <summary>
    /// Turns specialty text into NUCC codes: a 10-character code is itself; otherwise every word must appear in
    /// the code, grouping, classification, specialization or display name. At most
    /// <see cref="TaxonomyService.MaxResolvedCodes"/> codes. Internal use (no CQRS attribute): it is the
    /// provider search's <c>Specialty</c> filter.
    /// </summary>
    Task<IReadOnlyList<string>> Resolve(string text);

    /// <summary>Every known code with its display name, for naming codes in provider results. Cached.</summary>
    Task<IReadOnlyDictionary<string, string>> GetDisplayNames();

    /// <summary>Every known code with its full names, for the provider detail. Cached.</summary>
    Task<IReadOnlyDictionary<string, TaxonomyNames>> GetNames();
}

/// <summary>The NUCC names of one code. A plain record for in-process use, not an API model.</summary>
public sealed record TaxonomyNames(string DisplayName, string? Grouping, string Classification, string? Specialization);

/// <summary>
/// The NUCC taxonomy lookup: a paged search for the website's specialty picker, and the in-process
/// code-to-name and text-to-codes lookups the provider search uses. The whole set is under 1,000 rows, so the
/// lookups load it once and cache it for <see cref="CacheTime"/>.
/// </summary>
[ScopedLifetime]
public class TaxonomyService : ServiceBase, ITaxonomyService
{
    public const int MaxResolvedCodes = 200;

    private const string NamesCacheKey = "taxonomy-names";
    private const string ResolveCachePrefix = "taxonomy-resolve:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(10);

    public TaxonomyService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<TaxonomyListModel>> Get(TaxonomyListQueryModel query)
    {
        query.Validate();
        var lambda = _context.Taxonomy.AsNoTracking()
            .WhereEqualsCi(_context.Database, query.Section, x => x.Section);

        foreach (var token in Tokens(query.Search))
        {
            lambda = lambda.WhereContainsCi(_context.Database, token, x => x.Code, x => x.Grouping, x => x.Classification, x => x.Specialization, x => x.DisplayName);
        }

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<IReadOnlyList<string>> Resolve(string text)
    {
        var clean = (text ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return [];
        }

        if (clean.Length == DbEntity.Taxonomy.MaxLengthValues.Code && clean.All(char.IsAsciiLetterOrDigit))
        {
            return [clean.ToUpperInvariant()];
        }

        var key = ResolveCachePrefix + clean.ToLowerInvariant();
        if (_localCache.TryGet(key, out List<string>? cached) && cached is not null)
        {
            return cached;
        }

        var query = _context.Taxonomy.AsNoTracking().AsQueryable();
        foreach (var token in Tokens(clean))
        {
            query = query.WhereContainsCi(_context.Database, token, x => x.Code, x => x.Grouping, x => x.Classification, x => x.Specialization, x => x.DisplayName);
        }

        var codes = await query.OrderBy(x => x.Code).Select(x => x.Code).Take(MaxResolvedCodes).ToListAsync();
        _localCache.GetOrAdd(key, codes, CacheTime);
        return codes;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetDisplayNames()
        => (await GetNames()).ToDictionary(x => x.Key, x => x.Value.DisplayName, StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyDictionary<string, TaxonomyNames>> GetNames()
    {
        if (_localCache.TryGet(NamesCacheKey, out Dictionary<string, TaxonomyNames>? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await _context.Taxonomy.AsNoTracking()
            .Select(x => new { x.Code, x.DisplayName, x.Grouping, x.Classification, x.Specialization })
            .ToListAsync();
        var names = new Dictionary<string, TaxonomyNames>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in rows)
        {
            names[x.Code] = new TaxonomyNames(x.DisplayName, x.Grouping, x.Classification, x.Specialization);
        }

        _localCache.GetOrAdd(NamesCacheKey, names, CacheTime);
        return names;
    }

    /// <summary>The words of a search text, at most five, split on spaces, commas and slashes.</summary>
    internal static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty).Split([' ', ',', '/', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5);
}
