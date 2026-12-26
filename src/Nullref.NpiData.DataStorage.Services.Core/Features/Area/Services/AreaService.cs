using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;

public interface IAreaService
{
    /// <summary>One county as a place: population and household figures, metro area, providers per field and metro wages. A county with no data returns empty parts, not an error.</summary>
    [QueryMethod("County")]
    Task<AreaCountyModel> Get(string countyFips);

    /// <summary>The provider count and rate per 100,000 residents in every county for one field; what the shortage map's supply layer colors by. Cached for an hour.</summary>
    [QueryMethod("CountySupply")]
    Task<ListItemsModel<AreaCountySupplyModel>> GetCountySupply(string taxonomyGroup);

    /// <summary>The fields the supply is counted for.</summary>
    [QueryMethod("SupplyGroups")]
    Task<ListItemsModel<AreaSupplyGroupModel>> GetSupplyGroups();

    /// <summary>
    /// The area context of providers (internal use, no CQRS attribute): for each input in order, the context of its practice ZIP code, or <c>null</c> when the
    /// ZIP maps to no county. Four queries at most, however many providers.
    /// </summary>
    Task<IReadOnlyList<ProviderAreaContextModel?>> GetProviderContexts(IReadOnlyList<ProviderAreaInput> providers);
}

/// <summary>A provider's practice ZIP code and primary taxonomy code: the two things its area context depends on.</summary>
public sealed record ProviderAreaInput(string? Zip5, string? PrimaryTaxonomyCode);

/// <summary>
/// Area data (plan W7): Census figures, the county's metro area, provider supply computed from our own NPPES data and BLS wages. Describes places,
/// never providers. Provider counts reach a county through the practice ZIP code (<c>ZipCounty</c>), which is approximate. Designations stay owned by
/// <see cref="Features.ShortageArea.Services.IShortageAreaService"/>.
/// </summary>
[ScopedLifetime]
public class AreaService : ServiceBase, IAreaService
{
    private const int CountyFipsLength = 5;
    internal const string CountySupplyCachePrefix = "area-county-supply:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    public AreaService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<AreaCountyModel> Get(string countyFips)
    {
        var code = (countyFips ?? string.Empty).Trim();
        if (code.Length != CountyFipsLength || !code.All(char.IsAsciiDigit))
            throw new RequestValidationException(nameof(countyFips), "The county FIPS code must be five digits.");

        var countyName = await _context.ZipCounty.AsNoTracking()
            .Where(x => x.CountyFips == code && x.CountyName != null)
            .OrderBy(x => x.Zip5)
            .Select(x => x.CountyName)
            .FirstOrDefaultAsync();

        var demographics = await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && x.GeographyCode == code)
            .FirstOrDefaultAsync();

        var cbsa = await _context.CountyCbsa.AsNoTracking().Where(x => x.CountyFips == code).FirstOrDefaultAsync();

        var supply = await _context.AreaProviderSupply.AsNoTracking().Where(x => x.CountyFips == code).ToListAsync();
        var stateRates = await StateRates([code], supply.Select(x => x.TaxonomyGroup).Distinct().ToList());
        var state = code[..2];

        var wages = new List<AreaWageModel>();
        if (cbsa is { MetroType: CbsaMetroTypeConstants.Metro })
        {
            var socs = TaxonomyOccupations.All.Select(x => x.SocCode).Distinct().ToList();
            var rows = await _context.OccupationWage.AsNoTracking()
                .Where(x => x.AreaCode == cbsa.CbsaCode && socs.Contains(x.SocCode))
                .ToListAsync();
            wages = rows.OrderBy(x => x.SocCode, StringComparer.Ordinal).Select(x => x.ToModel()).ToList();
        }

        return new AreaCountyModel
        {
            CountyFips = code,
            CountyName = countyName,
            Demographics = demographics?.ToModel(),
            Cbsa = cbsa is null ? null : new AreaCbsaModel { CbsaCode = cbsa.CbsaCode, CbsaTitle = cbsa.CbsaTitle, MetroType = cbsa.MetroType },
            Supply = supply
                .OrderBy(x => TaxonomyGroups.All.ToList().IndexOf(x.TaxonomyGroup))
                .ThenBy(x => x.TaxonomyGroup, StringComparer.Ordinal)
                .Select(x => new AreaSupplyLineModel
                {
                    TaxonomyGroup = x.TaxonomyGroup,
                    ProviderCount = x.ProviderCount,
                    Per100k = x.Per100k,
                    StatePer100k = stateRates.GetValueOrDefault((state, x.TaxonomyGroup)),
                })
                .ToList(),
            Wages = wages,
        };
    }

    public async Task<ListItemsModel<AreaCountySupplyModel>> GetCountySupply(string taxonomyGroup)
    {
        var group = (taxonomyGroup ?? string.Empty).Trim();
        var known = TaxonomyGroups.All.FirstOrDefault(x => string.Equals(x, group, StringComparison.OrdinalIgnoreCase))
            ?? throw new RequestValidationException(nameof(taxonomyGroup), $"The field must be one of: {string.Join("; ", TaxonomyGroups.All)}.");

        var key = CountySupplyCachePrefix + known;
        if (_localCache.TryGet(key, out List<AreaCountySupplyModel>? cached) && cached is not null)
        {
            return new ListItemsModel<AreaCountySupplyModel> { Items = cached };
        }

        var rows = await _context.AreaProviderSupply.AsNoTracking().Where(x => x.TaxonomyGroup == known).ToListAsync();
        var items = rows
            .Select(x => new AreaCountySupplyModel { CountyFips = x.CountyFips, ProviderCount = x.ProviderCount, Per100k = x.Per100k })
            .ToList();

        // A county with people but no providers in the field has no row, and it is the most telling case on a map: it counts as 0, not as missing.
        // Only when the supply table has been computed at all, otherwise every county would claim zero providers.
        if (items.Count > 0 || await _context.AreaProviderSupply.AnyAsync())
        {
            var have = items.Select(x => x.CountyFips).ToHashSet(StringComparer.Ordinal);
            var populated = await _context.AreaDemographics.AsNoTracking()
                .Where(x => x.GeographyType == AreaGeographyConstants.County && x.Population > 0)
                .Select(x => x.GeographyCode)
                .ToListAsync();
            items.AddRange(populated.Where(x => !have.Contains(x)).Select(x => new AreaCountySupplyModel { CountyFips = x, ProviderCount = 0, Per100k = 0m }));
        }

        items = items.OrderBy(x => x.CountyFips, StringComparer.Ordinal).ToList();
        _localCache.GetOrAdd(key, items, CacheTime);
        return new ListItemsModel<AreaCountySupplyModel> { Items = items };
    }

    public Task<ListItemsModel<AreaSupplyGroupModel>> GetSupplyGroups() =>
        Task.FromResult(new ListItemsModel<AreaSupplyGroupModel> { Items = TaxonomyGroups.All.Select(x => new AreaSupplyGroupModel { Name = x }).ToList() });

    public async Task<IReadOnlyList<ProviderAreaContextModel?>> GetProviderContexts(IReadOnlyList<ProviderAreaInput> providers)
    {
        var result = new ProviderAreaContextModel?[providers.Count];
        var zips = providers.Select(x => x.Zip5).Where(x => !string.IsNullOrEmpty(x)).Distinct().Cast<string>().ToList();
        if (zips.Count == 0)
        {
            return result;
        }

        var counties = await _context.ZipCounty.AsNoTracking()
            .Where(x => zips.Contains(x.Zip5))
            .Select(x => new { x.Zip5, x.CountyFips, x.CountyName })
            .ToListAsync();
        if (counties.Count == 0)
        {
            return result;
        }

        var byZip = counties.ToDictionary(x => x.Zip5, StringComparer.OrdinalIgnoreCase);
        var fips = counties.Select(x => x.CountyFips).Distinct().ToList();

        var codes = providers.Select(x => x.PrimaryTaxonomyCode).Where(x => !string.IsNullOrEmpty(x)).Distinct().Cast<string>().ToList();
        var names = codes.Count == 0
            ? []
            : await _context.Taxonomy.AsNoTracking().Where(x => codes.Contains(x.Code)).Select(x => new { x.Code, x.Classification, x.Specialization }).ToListAsync();
        var groupByCode = names.ToDictionary(x => x.Code, x => TaxonomyGroups.Find(x.Classification, x.Specialization), StringComparer.OrdinalIgnoreCase);
        var occupationByCode = names.ToDictionary(x => x.Code, x => TaxonomyOccupations.Find(x.Classification, x.Specialization), StringComparer.OrdinalIgnoreCase);
        var groups = groupByCode.Values.Where(x => x is not null).Distinct().Cast<string>().ToList();

        var demographics = (await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && fips.Contains(x.GeographyCode))
            .ToListAsync()).ToDictionary(x => x.GeographyCode, StringComparer.Ordinal);

        var supplyComputed = groups.Count > 0 && await _context.AreaProviderSupply.AsNoTracking().AnyAsync();
        var supply = groups.Count == 0
            ? []
            : (await _context.AreaProviderSupply.AsNoTracking().Where(x => fips.Contains(x.CountyFips) && groups.Contains(x.TaxonomyGroup)).ToListAsync())
                .ToDictionary(x => (x.CountyFips, x.TaxonomyGroup), StringComparer.Ordinal.ToTupleComparer());
        var stateRates = supplyComputed ? await StateRates(fips, groups) : [];

        var socCodes = occupationByCode.Values.Where(x => x is not null).Select(x => x!.SocCode).Distinct().ToList();
        var cbsaByCounty = socCodes.Count == 0
            ? []
            : (await _context.CountyCbsa.AsNoTracking().Where(x => fips.Contains(x.CountyFips) && x.MetroType == CbsaMetroTypeConstants.Metro).ToListAsync())
                .ToDictionary(x => x.CountyFips, x => x.CbsaCode, StringComparer.Ordinal);
        var areaCodes = cbsaByCounty.Values.Distinct().ToList();
        var wages = areaCodes.Count == 0
            ? []
            : (await _context.OccupationWage.AsNoTracking().Where(x => areaCodes.Contains(x.AreaCode) && socCodes.Contains(x.SocCode)).ToListAsync())
                .ToDictionary(x => (x.AreaCode, x.SocCode), StringComparer.Ordinal.ToTupleComparer());

        var muaByCounty = (await _context.UnderservedArea.AsNoTracking().Where(x => fips.Contains(x.CountyFips)).ToListAsync())
            .GroupBy(x => x.CountyFips, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(x => x.DesignationType).ThenBy(x => x.Score ?? decimal.MaxValue).ThenBy(x => x.MuaId, StringComparer.Ordinal).Select(x => x.ToDesignation()).ToList(),
                StringComparer.Ordinal);

        var vaPoints = await VaPoints();
        var sitePoints = await HealthCenterPoints();
        var centroids = vaPoints.Count == 0 && sitePoints.Count == 0
            ? []
            : (await _context.ZipGeo.AsNoTracking()
                .Where(x => zips.Contains(x.Zip5) && x.Latitude != null && x.Longitude != null)
                .Select(x => new { x.Zip5, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value })
                .ToListAsync()).GroupBy(x => x.Zip5, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < providers.Count; i++)
        {
            if (providers[i].Zip5 is not { } zip || !byZip.TryGetValue(zip, out var county))
            {
                continue;
            }

            var context = new ProviderAreaContextModel { CountyFips = county.CountyFips, CountyName = county.CountyName };
            if (demographics.TryGetValue(county.CountyFips, out var d))
            {
                context.Population = d.Population;
                context.PopulationYear = d.SurveyYear;
            }

            var code = providers[i].PrimaryTaxonomyCode;
            var group = code is not null ? groupByCode.GetValueOrDefault(code) : null;
            if (group is not null)
            {
                context.SupplyGroup = group;
                if (supplyComputed)
                {
                    // A county with no row for a field has none of them: the table is complete once computed.
                    var row = supply.GetValueOrDefault((county.CountyFips, group));
                    context.SupplyCount = row?.ProviderCount ?? 0;
                    context.SupplyPer100k = row is not null ? row.Per100k : (d?.Population > 0 ? 0m : null);
                    context.StateSupplyPer100k = stateRates.GetValueOrDefault((county.CountyFips[..2], group));
                }
            }

            if (code is not null && occupationByCode.GetValueOrDefault(code) is { } occupation
                && cbsaByCounty.TryGetValue(county.CountyFips, out var area)
                && wages.TryGetValue((area, occupation.SocCode), out var wage)
                && (wage.AnnualMedian is not null || wage.HourlyMedian is not null))
            {
                context.Wage = wage.ToModel();
            }

            // Left null when no VA data is loaded or the ZIP has no centroid: unknown is not zero.
            if (vaPoints.Count > 0 && centroids.TryGetValue(zip, out var here))
            {
                context.VaFacilitiesWithin25Miles = vaPoints.Count(v => ProviderService.HaversineMiles(here.Latitude, here.Longitude, v.Latitude, v.Longitude) <= VaRadiusMiles);
            }

            if (muaByCounty.TryGetValue(county.CountyFips, out var mua))
            {
                context.UnderservedAreas = mua;
            }

            if (sitePoints.Count > 0 && centroids.TryGetValue(zip, out var siteHere))
            {
                context.HealthCenterSitesWithin10Miles = sitePoints.Count(v => ProviderService.HaversineMiles(siteHere.Latitude, siteHere.Longitude, v.Latitude, v.Longitude) <= HealthCenterRadiusMiles);
            }

            result[i] = context;
        }

        return result;
    }

    private const double HealthCenterRadiusMiles = 10;
    private const string HealthCenterPointsCacheKey = "area-health-center-points";

    /// <summary>
    /// The coordinates of every health center site, cached an hour (about 17,000 rows): the file's own coordinates, else the centre of the site's ZIP code.
    /// Sites with neither are left out.
    /// </summary>
    private async Task<List<(double Latitude, double Longitude)>> HealthCenterPoints()
    {
        if (_localCache.TryGet(HealthCenterPointsCacheKey, out List<(double Latitude, double Longitude)>? cached) && cached is not null)
        {
            return cached;
        }

        var sites = await _context.HealthCenterSite.AsNoTracking().Select(x => new { x.Zip5, x.Latitude, x.Longitude }).ToListAsync();
        var missing = sites.Where(x => x.Latitude == null || x.Longitude == null).Select(x => x.Zip5).Where(x => x != null).Distinct().Cast<string>().ToList();
        var byZip = missing.Count == 0
            ? new Dictionary<string, (double Latitude, double Longitude)>(StringComparer.OrdinalIgnoreCase)
            : (await _context.ZipGeo.AsNoTracking().Where(x => missing.Contains(x.Zip5) && x.Latitude != null && x.Longitude != null)
                .Select(x => new { x.Zip5, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value }).ToListAsync())
                .GroupBy(x => x.Zip5, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => (g.First().Latitude, g.First().Longitude), StringComparer.OrdinalIgnoreCase);

        var points = new List<(double Latitude, double Longitude)>();
        foreach (var site in sites)
        {
            if (site.Latitude is { } lat && site.Longitude is { } lng)
            {
                points.Add((lat, lng));
            }
            else if (site.Zip5 is { } zip && byZip.TryGetValue(zip, out var c))
            {
                points.Add(c);
            }
        }

        _localCache.GetOrAdd(HealthCenterPointsCacheKey, points, CacheTime);
        return points;
    }

    private const double VaRadiusMiles = 25;
    private const string VaPointsCacheKey = "area-va-points";

    /// <summary>The coordinates of every VA facility that has them, cached an hour (a few hundred rows).</summary>
    private async Task<List<(double Latitude, double Longitude)>> VaPoints()
    {
        if (_localCache.TryGet(VaPointsCacheKey, out List<(double Latitude, double Longitude)>? cached) && cached is not null)
        {
            return cached;
        }

        var points = (await _context.VaFacility.AsNoTracking()
            .Where(x => x.Latitude != null && x.Longitude != null)
            .Select(x => new { Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value })
            .ToListAsync()).Select(x => (x.Latitude, x.Longitude)).ToList();
        _localCache.GetOrAdd(VaPointsCacheKey, points, CacheTime);
        return points;
    }

    /// <summary>
    /// The providers per 100,000 residents of each state and field, over the counties whose population is loaded (the numerator counts only those, so the
    /// rate is not skewed by counties with no denominator). Keyed by the state FIPS (two digits) and the field.
    /// </summary>
    private async Task<Dictionary<(string State, string Group), decimal>> StateRates(IReadOnlyCollection<string> countyFips, IReadOnlyCollection<string> groups)
    {
        var result = new Dictionary<(string, string), decimal>();
        var states = countyFips.Select(x => x[..2]).Distinct().ToList();
        if (states.Count == 0 || groups.Count == 0)
        {
            return result;
        }

        var population = await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && x.Population > 0 && states.Contains(x.GeographyCode.Substring(0, 2)))
            .GroupBy(x => x.GeographyCode.Substring(0, 2))
            .Select(g => new { State = g.Key, Population = g.Sum(x => (long)x.Population!.Value) })
            .ToListAsync();
        if (population.Count == 0)
        {
            return result;
        }

        var providers = await (
            from s in _context.AreaProviderSupply.AsNoTracking()
            join d in _context.AreaDemographics.AsNoTracking() on s.CountyFips equals d.GeographyCode
            where d.GeographyType == AreaGeographyConstants.County && d.Population > 0
                && states.Contains(s.CountyFips.Substring(0, 2)) && groups.Contains(s.TaxonomyGroup)
            group s by new { State = s.CountyFips.Substring(0, 2), s.TaxonomyGroup } into g
            select new { g.Key.State, g.Key.TaxonomyGroup, Count = g.Sum(x => (long)x.ProviderCount) }).ToListAsync();

        var byState = population.ToDictionary(x => x.State, x => x.Population, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            foreach (var (state, people) in byState)
            {
                var count = providers.FirstOrDefault(x => x.State == state && x.TaxonomyGroup == group)?.Count ?? 0;
                result[(state, group)] = Math.Round(count * 100000m / people, 2);
            }
        }

        return result;
    }
}

internal static class TupleComparer
{
    /// <summary>A comparer for a pair of strings built from one string comparer.</summary>
    public static IEqualityComparer<(string, string)> ToTupleComparer(this StringComparer comparer) => new PairComparer(comparer);

    private sealed class PairComparer(StringComparer comparer) : IEqualityComparer<(string, string)>
    {
        public bool Equals((string, string) x, (string, string) y) => comparer.Equals(x.Item1, y.Item1) && comparer.Equals(x.Item2, y.Item2);

        public int GetHashCode((string, string) obj) => HashCode.Combine(comparer.GetHashCode(obj.Item1), comparer.GetHashCode(obj.Item2));
    }
}
