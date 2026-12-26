using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;

public interface ILandingService
{
    /// <summary>Every specialty that has providers, with the national count; the hub page <c>/specialty</c> lists them.</summary>
    [QueryMethod("Specialties")]
    Task<ListItemsModel<LandingSpecialtyCountModel>> GetSpecialties();

    /// <summary>Every state and territory with providers; the hub page <c>/location</c> lists them.</summary>
    [QueryMethod("States")]
    Task<ListItemsModel<LandingStateCountModel>> GetStates();

    /// <summary>A specialty nationwide: the count and the states with the most providers.</summary>
    [QueryMethod("Specialty")]
    Task<LandingSpecialtyPageModel> GetSpecialty(string slug);

    /// <summary>A specialty in one state: the count, the top cities and the field's rate per 100,000 residents.</summary>
    [QueryMethod("SpecialtyState")]
    Task<LandingSpecialtyStatePageModel> GetSpecialtyState(string slug, string state);

    /// <summary>A specialty in one city.</summary>
    [QueryMethod("SpecialtyCity")]
    Task<LandingSpecialtyCityPageModel> GetSpecialtyCity(string slug, string state, string city);

    /// <summary>Every specialty in one state.</summary>
    [QueryMethod("LocationState")]
    Task<LandingLocationStatePageModel> GetLocationState(string state);

    /// <summary>Every specialty with at least five providers in one city.</summary>
    [QueryMethod("LocationCity")]
    Task<LandingLocationCityPageModel> GetLocationCity(string state, string city);

    /// <summary>The charts of a specialty page, nationally or for one state (empty <paramref name="state"/> is the country): county rates, graduation bands, registrations, billing organizations and the top areas.</summary>
    [QueryMethod("SpecialtyInsights")]
    Task<LandingSpecialtyInsightsModel> GetSpecialtyInsights(string slug, string? state);

    /// <summary>The charts of a location page: a state, or one city of it (the registrations and county rates stay at state level).</summary>
    [QueryMethod("LocationInsights")]
    Task<LandingLocationInsightsModel> GetLocationInsights(string state, string? city);

    /// <summary>The charts of the home page: the whole country.</summary>
    [QueryMethod("RegistryInsights")]
    Task<LandingLocationInsightsModel> GetRegistryInsights();

    /// <summary>The largest fields of one county, for the shortage map's county panel.</summary>
    [QueryMethod("CountyInsights")]
    Task<LandingCountyInsightsModel> GetCountyInsights(string countyFips);

    /// <summary>Every taxonomy code with its landing slug. Internal use (no CQRS attribute): the sitemap builds its specialty URLs from it.</summary>
    Task<IReadOnlyDictionary<string, string>> SlugsByCode();

    /// <summary>One specialty by landing slug. Internal use (no CQRS attribute): the market brief resolves its specialty with it. <see cref="EntityNotFoundException"/> for an unknown slug.</summary>
    Task<LandingSpecialtyModel> FindSpecialty(string slug);

    /// <summary>Every specialty (taxonomy with a slug), by taxonomy code. Internal use (no CQRS attribute).</summary>
    Task<IReadOnlyDictionary<string, LandingSpecialtyModel>> SpecialtiesByCode();
}

/// <summary>
/// The search-engine landing pages (plan W9): specialty by state and city, and places. Read from <c>landing_specialty_area</c> and <c>landing_city</c>, which
/// the importer recomputes after every NPPES load; nothing here counts providers live. Each page says whether it is indexable (five providers or more) so the
/// website can mark thin pages <c>noindex</c>. The same rule keeps them out of the sitemap.
/// </summary>
[ScopedLifetime]
public partial class LandingService : ServiceBase, ILandingService
{
    private const int TopStatesCount = 10;
    private const int TopCitiesCount = 10;
    private const int TopSpecialtiesCount = 25;
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);
    internal const string TaxonomyCacheKey = "landing-taxonomies";

    public LandingService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>A taxonomy with its slug. Slugs are unique: the second of two taxonomies with the same words gets its code appended.</summary>
    internal sealed record TaxonomyInfo(string Code, string Slug, string Name, string Classification, string? Specialization);

    public async Task<ListItemsModel<LandingSpecialtyCountModel>> GetSpecialties()
    {
        var taxonomies = await Taxonomies();
        var counts = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.CitySlug == string.Empty && x.TaxonomyCode != string.Empty)
            .GroupBy(x => x.TaxonomyCode)
            .Select(g => new { Code = g.Key, Count = g.Sum(x => x.ProviderCount) })
            .ToListAsync();
        var items = counts
            .Where(x => taxonomies.ByCode.ContainsKey(x.Code))
            .Select(x => SpecialtyCount(taxonomies.ByCode[x.Code], x.Count))
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .ToList();
        return new ListItemsModel<LandingSpecialtyCountModel> { Items = items };
    }

    public async Task<ListItemsModel<LandingStateCountModel>> GetStates()
    {
        var totals = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.CitySlug == string.Empty && x.TaxonomyCode == string.Empty)
            .Select(x => new { x.State, x.ProviderCount })
            .ToListAsync();
        var items = totals
            .Where(x => UsStates.Find(x.State) is not null)
            .Select(x => StateCount(x.State, x.ProviderCount))
            .OrderBy(x => x.StateName, StringComparer.Ordinal)
            .ToList();
        return new ListItemsModel<LandingStateCountModel> { Items = items };
    }

    public async Task<LandingSpecialtyPageModel> GetSpecialty(string slug)
    {
        var taxonomy = await FindTaxonomy(slug);
        var perState = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.TaxonomyCode == taxonomy.Code && x.CitySlug == string.Empty)
            .Select(x => new { x.State, x.ProviderCount })
            .ToListAsync();
        var total = perState.Sum(x => x.ProviderCount);
        return new LandingSpecialtyPageModel
        {
            Specialty = ToModel(taxonomy),
            ProviderCount = total,
            TopStates = perState
                .Where(x => UsStates.Find(x.State) is not null)
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.State, StringComparer.Ordinal)
                .Take(TopStatesCount)
                .Select(x => StateCount(x.State, x.ProviderCount))
                .ToList(),
            IsIndexable = total >= LandingRules.IndexingThreshold,
        };
    }

    public async Task<LandingSpecialtyStatePageModel> GetSpecialtyState(string slug, string state)
    {
        var taxonomy = await FindTaxonomy(slug);
        var usState = FindState(state);
        var count = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.TaxonomyCode == taxonomy.Code && x.State == usState.Code && x.CitySlug == string.Empty)
            .Select(x => (int?)x.ProviderCount)
            .FirstOrDefaultAsync() ?? throw new EntityNotFoundException($"landing:{slug}:{state}");

        var rows = await (
            from a in _context.LandingSpecialtyArea.AsNoTracking()
            join c in _context.LandingCity.AsNoTracking() on new { a.State, a.CitySlug } equals new { c.State, c.CitySlug }
            where a.TaxonomyCode == taxonomy.Code && a.State == usState.Code && a.CitySlug != string.Empty
            select new { c.CitySlug, c.CityName, a.ProviderCount })
            .ToListAsync();

        return new LandingSpecialtyStatePageModel
        {
            Specialty = ToModel(taxonomy),
            State = usState.Code,
            StateName = usState.Name,
            ProviderCount = count,
            TopCities = rows
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.CitySlug, StringComparer.Ordinal)
                .Take(TopCitiesCount)
                .Select(x => new LandingCityCountModel { CitySlug = x.CitySlug, CityName = x.CityName, ProviderCount = x.ProviderCount })
                .ToList(),
            Supply = await Supply(taxonomy, usState),
            IsIndexable = count >= LandingRules.IndexingThreshold,
        };
    }

    public async Task<LandingSpecialtyCityPageModel> GetSpecialtyCity(string slug, string state, string city)
    {
        var taxonomy = await FindTaxonomy(slug);
        var usState = FindState(state);
        var place = await FindCity(usState, city);
        var count = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.TaxonomyCode == taxonomy.Code && x.State == usState.Code && x.CitySlug == place.CitySlug)
            .Select(x => (int?)x.ProviderCount)
            .FirstOrDefaultAsync();
        return new LandingSpecialtyCityPageModel
        {
            Specialty = ToModel(taxonomy),
            City = ToModel(place, usState),
            ProviderCount = count,
            IsIndexable = count is >= LandingRules.IndexingThreshold,
        };
    }

    public async Task<LandingLocationStatePageModel> GetLocationState(string state)
    {
        var usState = FindState(state);
        var taxonomies = await Taxonomies();
        var rows = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.State == usState.Code && x.CitySlug == string.Empty)
            .Select(x => new { x.TaxonomyCode, x.ProviderCount })
            .ToListAsync();
        var total = rows.Where(x => x.TaxonomyCode == string.Empty).Select(x => (int?)x.ProviderCount).FirstOrDefault()
            ?? throw new EntityNotFoundException($"landing:location:{state}");

        var cities = await _context.LandingCity.AsNoTracking().Where(x => x.State == usState.Code).ToListAsync();
        return new LandingLocationStatePageModel
        {
            State = usState.Code,
            StateName = usState.Name,
            ProviderCount = total,
            TopCities = cities
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.CitySlug, StringComparer.Ordinal)
                .Take(TopCitiesCount)
                .Select(x => new LandingCityCountModel { CitySlug = x.CitySlug, CityName = x.CityName, ProviderCount = x.ProviderCount })
                .ToList(),
            TopSpecialties = rows
                .Where(x => x.TaxonomyCode != string.Empty && taxonomies.ByCode.ContainsKey(x.TaxonomyCode))
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.TaxonomyCode, StringComparer.Ordinal)
                .Take(TopSpecialtiesCount)
                .Select(x => SpecialtyCount(taxonomies.ByCode[x.TaxonomyCode], x.ProviderCount))
                .ToList(),
            IsIndexable = total >= LandingRules.IndexingThreshold,
        };
    }

    public async Task<LandingLocationCityPageModel> GetLocationCity(string state, string city)
    {
        var usState = FindState(state);
        var place = await FindCity(usState, city);
        var taxonomies = await Taxonomies();
        var rows = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.State == usState.Code && x.CitySlug == place.CitySlug)
            .Select(x => new { x.TaxonomyCode, x.ProviderCount })
            .ToListAsync();
        return new LandingLocationCityPageModel
        {
            City = ToModel(place, usState),
            Specialties = rows
                .Where(x => taxonomies.ByCode.ContainsKey(x.TaxonomyCode))
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.TaxonomyCode, StringComparer.Ordinal)
                .Select(x => SpecialtyCount(taxonomies.ByCode[x.TaxonomyCode], x.ProviderCount))
                .ToList(),
            IsIndexable = place.ProviderCount >= LandingRules.IndexingThreshold,
        };
    }

    public async Task<IReadOnlyDictionary<string, string>> SlugsByCode() =>
        (await Taxonomies()).ByCode.ToDictionary(x => x.Key, x => x.Value.Slug, StringComparer.OrdinalIgnoreCase);

    public async Task<LandingSpecialtyModel> FindSpecialty(string slug) => ToModel(await FindTaxonomy(slug));

    public async Task<IReadOnlyDictionary<string, LandingSpecialtyModel>> SpecialtiesByCode() =>
        (await Taxonomies()).ByCode.ToDictionary(x => x.Key, x => ToModel(x.Value), StringComparer.OrdinalIgnoreCase);

    private static UsStates.State FindState(string state) =>
        UsStates.Find(state) ?? throw new EntityNotFoundException($"landing:state:{state}");

    private async Task<DbEntity.LandingCity> FindCity(UsStates.State state, string citySlug)
    {
        var slug = (citySlug ?? string.Empty).Trim().ToLowerInvariant();
        return await _context.LandingCity.AsNoTracking()
            .FirstOrDefaultAsync(x => x.State == state.Code && x.CitySlug == slug)
            ?? throw new EntityNotFoundException($"landing:city:{state.Code}:{citySlug}");
    }

    private async Task<TaxonomyInfo> FindTaxonomy(string slug)
    {
        var taxonomies = await Taxonomies();
        return taxonomies.BySlug.GetValueOrDefault((slug ?? string.Empty).Trim().ToLowerInvariant())
            ?? throw new EntityNotFoundException($"landing:specialty:{slug}");
    }

    internal sealed record TaxonomyIndex(IReadOnlyDictionary<string, TaxonomyInfo> BySlug, IReadOnlyDictionary<string, TaxonomyInfo> ByCode);

    /// <summary>The taxonomies by slug and by code, cached an hour. The slug is a pure function of the words, so it never changes between loads unless NUCC does.</summary>
    internal async Task<TaxonomyIndex> Taxonomies()
    {
        if (_localCache.TryGet(TaxonomyCacheKey, out TaxonomyIndex? cached) && cached is not null)
        {
            return cached;
        }

        var rows = await _context.Taxonomy.AsNoTracking()
            .Select(x => new { x.Code, x.Classification, x.Specialization })
            .ToListAsync();
        var bySlug = new Dictionary<string, TaxonomyInfo>(StringComparer.Ordinal);
        var byCode = new Dictionary<string, TaxonomyInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows.OrderBy(x => x.Code, StringComparer.Ordinal))
        {
            var slug = Slugs.ForTaxonomy(row.Classification, row.Specialization);
            if (slug.Length == 0)
            {
                continue;
            }

            if (bySlug.ContainsKey(slug))
            {
                slug = Slugs.Make($"{slug} {row.Code}");
            }

            var name = string.IsNullOrWhiteSpace(row.Specialization) ? row.Classification : $"{row.Specialization} ({row.Classification})";
            var info = new TaxonomyInfo(row.Code, slug, name, row.Classification, row.Specialization);
            bySlug[slug] = info;
            byCode[row.Code] = info;
        }

        var index = new TaxonomyIndex(bySlug, byCode);
        _localCache.GetOrAdd(TaxonomyCacheKey, index, CacheTime);
        return index;
    }

    private async Task<LandingSupplyModel?> Supply(TaxonomyInfo taxonomy, UsStates.State state)
    {
        var field = TaxonomyGroups.Find(taxonomy.Classification, taxonomy.Specialization);
        if (field is null)
        {
            return null;
        }

        var rows = await (
            from s in _context.AreaProviderSupply.AsNoTracking()
            join d in _context.AreaDemographics.AsNoTracking() on s.CountyFips equals d.GeographyCode
            where s.TaxonomyGroup == field && d.GeographyType == AreaGeographyConstants.County && d.Population > 0
            select new { s.CountyFips, s.ProviderCount })
            .ToListAsync();
        var populations = await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && x.Population > 0)
            .Select(x => new { x.GeographyCode, Population = x.Population!.Value })
            .ToListAsync();
        if (populations.Count == 0)
        {
            return null;
        }

        static decimal? Rate(long providers, long people) => people > 0 ? Math.Round(providers * 100000m / people, 2) : null;
        var inState = rows.Where(x => x.CountyFips.StartsWith(state.Fips, StringComparison.Ordinal)).Sum(x => (long)x.ProviderCount);
        var statePeople = populations.Where(x => x.GeographyCode.StartsWith(state.Fips, StringComparison.Ordinal)).Sum(x => (long)x.Population);
        return new LandingSupplyModel
        {
            TaxonomyGroup = field,
            StatePer100k = Rate(inState, statePeople),
            NationalPer100k = Rate(rows.Sum(x => (long)x.ProviderCount), populations.Sum(x => (long)x.Population)),
        };
    }

    private static LandingSpecialtyModel ToModel(TaxonomyInfo x) =>
        new() { Slug = x.Slug, Name = x.Name, TaxonomyCode = x.Code, Classification = x.Classification, Specialization = x.Specialization };

    private static LandingSpecialtyCountModel SpecialtyCount(TaxonomyInfo x, int count) =>
        new() { Slug = x.Slug, Name = x.Name, ProviderCount = count };

    private static LandingStateCountModel StateCount(string code, int count)
    {
        var state = UsStates.Find(code)!;
        return new LandingStateCountModel { State = state.Code, StateName = state.Name, ProviderCount = count };
    }

    private static LandingCityModel ToModel(DbEntity.LandingCity x, UsStates.State state) =>
        new()
        {
            State = state.Code, StateName = state.Name, CitySlug = x.CitySlug, CityName = x.CityName, CountyFips = x.CountyFips, CountyName = x.CountyName,
            SplitByCounty = x.SplitByCounty, ProviderCount = x.ProviderCount,
        };
}
