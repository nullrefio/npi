using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Services;

public interface IShortageAreaService
{
    /// <summary>Every county with at least one designation, one row per county and layer. What the shortage map colours by. Cached for an hour.</summary>
    [QueryMethod("CountySummary")]
    Task<ListItemsModel<ShortageCountySummaryModel>> Get();

    /// <summary>One county's designations, active provider count and most common specialties. A valid county with no designation is not an error: it has an empty list.</summary>
    [QueryMethod("County")]
    Task<ShortageCountyDetailModel> Get(string fips);
}

/// <summary>
/// The shortage map's data (plan M2). HRSA designations (HPSA by discipline, plus MUA/P) are combined per county. Facility HPSA designations are left out
/// of both the counts and the colours (they describe one clinic, not an area). Provider counts reach a county through the practice ZIP code
/// (<c>ZipCounty</c>), which is approximate.
/// </summary>
[ScopedLifetime]
public class ShortageAreaService : ServiceBase, IShortageAreaService
{
    internal const string SummaryCacheKey = "shortage-county-summary";
    private const int TopSpecialtyCount = 10;
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    public ShortageAreaService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ListItemsModel<ShortageCountySummaryModel>> Get()
    {
        if (_localCache.TryGet(SummaryCacheKey, out List<ShortageCountySummaryModel>? cached) && cached is not null)
        {
            return new ListItemsModel<ShortageCountySummaryModel> { Items = cached };
        }

        var hpsa = await _context.ShortageArea.AsNoTracking()
            .Where(x => x.DesignationType != HpsaDesignationTypeConstants.Facility)
            .GroupBy(x => new { x.CountyFips, x.Discipline })
            .Select(g => new { g.Key.CountyFips, g.Key.Discipline, Count = g.Count(), Score = g.Max(x => x.Score) })
            .ToListAsync();

        var mua = await _context.UnderservedArea.AsNoTracking()
            .GroupBy(x => x.CountyFips)
            .Select(g => new { CountyFips = g.Key, Count = g.Count(), Score = g.Min(x => x.Score) })
            .ToListAsync();

        var items = hpsa
            .Select(x => new ShortageCountySummaryModel { CountyFips = x.CountyFips, Layer = x.Discipline.ToLayer(), DesignationCount = x.Count, Score = x.Score })
            .Concat(mua.Select(x => new ShortageCountySummaryModel { CountyFips = x.CountyFips, Layer = ShortageMapLayerConstants.MedicallyUnderserved, DesignationCount = x.Count, Score = x.Score }))
            .OrderBy(x => x.CountyFips, StringComparer.Ordinal)
            .ThenBy(x => x.Layer)
            .ToList();

        _localCache.GetOrAdd(SummaryCacheKey, items, CacheTime);
        return new ListItemsModel<ShortageCountySummaryModel> { Items = items };
    }

    public async Task<ShortageCountyDetailModel> Get(string fips)
    {
        var code = (fips ?? string.Empty).Trim();
        if (code.Length != DbEntity.ShortageArea.MaxLengthValues.CountyFips || !code.All(char.IsAsciiDigit))
            throw new RequestValidationException(nameof(fips), "The county FIPS code must be five digits.");

        var hpsa = await _context.ShortageArea.AsNoTracking()
            .Where(x => x.CountyFips == code && x.DesignationType != HpsaDesignationTypeConstants.Facility)
            .ToListAsync();
        var mua = await _context.UnderservedArea.AsNoTracking()
            .Where(x => x.CountyFips == code)
            .ToListAsync();

        var designations = hpsa
            .OrderBy(x => x.Discipline).ThenByDescending(x => x.Score).ThenBy(x => x.HpsaId, StringComparer.Ordinal)
            .Select(x => x.ToDesignation())
            .Concat(mua.OrderBy(x => x.Score).ThenBy(x => x.MuaId, StringComparer.Ordinal).Select(x => x.ToDesignation()))
            .ToList();

        var countyName = await _context.ZipCounty.AsNoTracking()
            .Where(x => x.CountyFips == code && x.CountyName != null)
            .OrderBy(x => x.Zip5)
            .Select(x => x.CountyName)
            .FirstOrDefaultAsync();

        var providers = _context.Provider.AsNoTracking()
            .WhereActive()
            .Where(x => x.PracticePostalCode5 != null
                && _context.ZipCounty.Any(z => z.Zip5 == x.PracticePostalCode5 && z.CountyFips == code));

        var providerCount = await providers.CountAsync();

        var top = providerCount == 0
            ? []
            : await (
                from p in providers
                join t in _context.ProviderTaxonomy.AsNoTracking() on p.Id equals t.ProviderId
                where t.IsPrimary
                group t by t.TaxonomyCode into g
                orderby g.Count() descending, g.Key
                select new { TaxonomyCode = g.Key, Count = g.Count() })
                .Take(TopSpecialtyCount)
                .ToListAsync();

        var codes = top.Select(x => x.TaxonomyCode).ToList();
        var names = codes.Count == 0
            ? new Dictionary<string, string>()
            : await _context.Taxonomy.AsNoTracking().Where(x => codes.Contains(x.Code)).ToDictionaryAsync(x => x.Code, x => x.DisplayName);

        return new ShortageCountyDetailModel
        {
            CountyFips = code,
            CountyName = countyName,
            Designations = designations,
            ActiveProviderCount = providerCount,
            TopSpecialties = top
                .Select(x => new ShortageCountySpecialtyModel
                {
                    TaxonomyCode = x.TaxonomyCode,
                    DisplayName = names.GetValueOrDefault(x.TaxonomyCode) ?? x.TaxonomyCode,
                    ProviderCount = x.Count,
                })
                .ToList(),
        };
    }
}
