using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;

/// <summary>
/// The chart data of the landing pages (plan executive phase 1, G7). Everything is read from computed tables (<c>market_supply</c>, <c>registration_month</c>,
/// <c>landing_specialty_area</c>, <c>provider_billing_organization</c>) and census population; nothing counts the registry live except the billing organization
/// ranking, which joins the computed pairs to the provider table. Results are cached a day, and the cache key carries the compute time of the tables it reads, so a
/// recompute (a separate process) makes the next request build fresh numbers without anyone clearing a cache.
/// </summary>
public partial class LandingService
{
    private static readonly TimeSpan InsightsCacheTime = TimeSpan.FromDays(1);
    internal const int InsightRegistrationMonths = 36;
    internal const int RegistryRegistrationMonths = 120;
    internal const int TopBarCount = 10;
    internal const int TopLocationSpecialtyCount = 15;

    /// <summary>The compute time of a computed table, as a cache key part and as the as-of date of the charts.</summary>
    private async Task<DateTime?> SupplyTime() =>
        await _context.MarketSupply.AsNoTracking().OrderByDescending(x => x.ComputedTimestamp).Select(x => (DateTime?)x.ComputedTimestamp).FirstOrDefaultAsync();

    private async Task<DateTime?> RegistrationTime() =>
        await _context.RegistrationMonth.AsNoTracking().OrderByDescending(x => x.ComputedTimestamp).Select(x => (DateTime?)x.ComputedTimestamp).FirstOrDefaultAsync();

    private static LocalDateTime? Local(DateTime? value) => value?.ToLocalDateTime();

    public async Task<LandingSpecialtyInsightsModel> GetSpecialtyInsights(string slug, string? state)
    {
        var taxonomy = await FindTaxonomy(slug);
        var usState = string.IsNullOrWhiteSpace(state) ? null : FindState(state);
        var supplyTime = await SupplyTime();
        var registrationTime = await RegistrationTime();
        var key = $"landing-insights:specialty:{taxonomy.Code}:{usState?.Code}:{supplyTime?.Ticks}:{registrationTime?.Ticks}";
        if (_localCache.TryGet(key, out LandingSpecialtyInsightsModel? cached) && cached is not null)
        {
            return cached;
        }

        var rows = (await _context.MarketSupply.AsNoTracking().Where(x => x.TaxonomyCode == taxonomy.Code).ToListAsync())
            .Where(x => usState is null || x.CountyFips.StartsWith(usState.Fips, StringComparison.Ordinal))
            .ToList();
        var population = await Populations(usState);
        var model = new LandingSpecialtyInsightsModel { Slug = taxonomy.Slug, State = usState?.Code };
        if (rows.Count > 0)
        {
            model.SupplyComputed = Local(supplyTime);
            model.PopulationYear = population.Year;
            model.Counties = CountyRates(rows.ToDictionary(x => x.CountyFips, x => x.ProviderCount, StringComparer.Ordinal), population.ByCounty);
            model.GraduationBands = new InsightGraduationBandsModel
            {
                ProviderCount = rows.Sum(x => x.ProviderCount),
                KnownGraduationYearCount = rows.Sum(x => x.KnownGraduationYearCount),
                Years0To9 = rows.Sum(x => x.Years0To9),
                Years10To19 = rows.Sum(x => x.Years10To19),
                Years20To29 = rows.Sum(x => x.Years20To29),
                Years30To39 = rows.Sum(x => x.Years30To39),
                Years40Plus = rows.Sum(x => x.Years40Plus),
            };
            model.TopAreas = usState is null
                ? rows.GroupBy(x => x.CountyFips[..2]).Select(g => new { Fips = g.Key, Count = g.Sum(x => x.ProviderCount) })
                    .Select(x => new { State = UsStates.All.FirstOrDefault(s => s.Fips == x.Fips), x.Count })
                    .Where(x => x.State is not null)
                    .OrderByDescending(x => x.Count).ThenBy(x => x.State!.Code, StringComparer.Ordinal).Take(TopBarCount)
                    .Select(x => new InsightBarModel { Label = x.State!.Name, Code = x.State.Code, Value = x.Count }).ToList()
                : rows.OrderByDescending(x => x.ProviderCount).ThenBy(x => x.CountyFips, StringComparer.Ordinal).Take(TopBarCount)
                    .Select(x => new InsightBarModel { Label = population.Names.GetValueOrDefault(x.CountyFips) ?? x.CountyFips, Code = x.CountyFips, Value = x.ProviderCount }).ToList();
        }

        model.Registrations = await Registrations(taxonomy.Code, usState?.Code ?? string.Empty, InsightRegistrationMonths, registrationTime);
        if (model.Registrations.Count > 0)
        {
            model.RegistrationsComputed = Local(registrationTime);
        }

        var billing = await BillingOrganizationBars(taxonomy.Code, usState?.Code);
        if (billing.Bars.Count > 0)
        {
            model.BillingOrganizations = billing.Bars;
            model.BillingComputed = Local(billing.Computed);
        }

        _localCache.GetOrAdd(key, model, InsightsCacheTime);
        return model;
    }

    public async Task<LandingLocationInsightsModel> GetLocationInsights(string state, string? city)
    {
        var usState = FindState(state);
        var place = string.IsNullOrWhiteSpace(city) ? null : await FindCity(usState, city);
        var supplyTime = await SupplyTime();
        var registrationTime = await RegistrationTime();
        var key = $"landing-insights:location:{usState.Code}:{place?.CitySlug}:{supplyTime?.Ticks}:{registrationTime?.Ticks}:{place?.ComputedTimestamp.Ticks}";
        if (_localCache.TryGet(key, out LandingLocationInsightsModel? cached) && cached is not null)
        {
            return cached;
        }

        var taxonomies = await Taxonomies();
        var citySlug = place?.CitySlug ?? string.Empty;
        var areaRows = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.State == usState.Code && x.CitySlug == citySlug && x.TaxonomyCode != string.Empty)
            .Select(x => new { x.TaxonomyCode, x.ProviderCount, x.ComputedTimestamp })
            .ToListAsync();
        var model = new LandingLocationInsightsModel { Scope = place is null ? "State" : "City" };
        model.TopSpecialties = areaRows
            .Where(x => taxonomies.ByCode.ContainsKey(x.TaxonomyCode))
            .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.TaxonomyCode, StringComparer.Ordinal)
            .Take(TopLocationSpecialtyCount)
            .Select(x => new InsightBarModel { Label = taxonomies.ByCode[x.TaxonomyCode].Name, Code = taxonomies.ByCode[x.TaxonomyCode].Slug, Value = x.ProviderCount })
            .ToList();
        if (areaRows.Count > 0)
        {
            model.SpecialtiesComputed = Local(areaRows.Max(x => x.ComputedTimestamp));
        }

        model.Registrations = await Registrations(string.Empty, usState.Code, InsightRegistrationMonths, registrationTime);
        if (model.Registrations.Count > 0)
        {
            model.RegistrationsComputed = Local(registrationTime);
        }

        if (place is null)
        {
            var counts = await AllFieldsByCounty();
            var population = await Populations(usState);
            var inState = counts.Where(x => x.Key.StartsWith(usState.Fips, StringComparison.Ordinal)).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
            if (inState.Count > 0)
            {
                model.Counties = CountyRates(inState, population.ByCounty);
                model.SupplyComputed = Local(supplyTime);
                model.PopulationYear = population.Year;
            }
        }

        _localCache.GetOrAdd(key, model, InsightsCacheTime);
        return model;
    }

    public async Task<LandingLocationInsightsModel> GetRegistryInsights()
    {
        var supplyTime = await SupplyTime();
        var registrationTime = await RegistrationTime();
        var key = $"landing-insights:registry:{supplyTime?.Ticks}:{registrationTime?.Ticks}";
        if (_localCache.TryGet(key, out LandingLocationInsightsModel? cached) && cached is not null)
        {
            return cached;
        }

        var taxonomies = await Taxonomies();
        var areaRows = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.CitySlug == string.Empty && x.TaxonomyCode != string.Empty)
            .GroupBy(x => x.TaxonomyCode)
            .Select(g => new { Code = g.Key, Count = g.Sum(x => x.ProviderCount), Computed = g.Max(x => x.ComputedTimestamp) })
            .ToListAsync();
        var model = new LandingLocationInsightsModel { Scope = "Country" };
        model.TopSpecialties = areaRows
            .Where(x => taxonomies.ByCode.ContainsKey(x.Code))
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code, StringComparer.Ordinal)
            .Take(TopBarCount)
            .Select(x => new InsightBarModel { Label = taxonomies.ByCode[x.Code].Name, Code = taxonomies.ByCode[x.Code].Slug, Value = x.Count })
            .ToList();
        if (areaRows.Count > 0)
        {
            model.SpecialtiesComputed = Local(areaRows.Max(x => x.Computed));
        }

        model.Registrations = await Registrations(string.Empty, string.Empty, RegistryRegistrationMonths, registrationTime);
        if (model.Registrations.Count > 0)
        {
            model.RegistrationsComputed = Local(registrationTime);
        }

        var counts = await AllFieldsByCounty();
        if (counts.Count > 0)
        {
            var population = await Populations(null);
            model.Counties = CountyRates(counts, population.ByCounty);
            model.SupplyComputed = Local(supplyTime);
            model.PopulationYear = population.Year;
        }

        _localCache.GetOrAdd(key, model, InsightsCacheTime);
        return model;
    }

    public async Task<LandingCountyInsightsModel> GetCountyInsights(string countyFips)
    {
        var fips = (countyFips ?? string.Empty).Trim();
        if (fips.Length != 5 || !fips.All(char.IsAsciiDigit))
        {
            throw new EntityNotFoundException($"landing:county:{countyFips}");
        }

        var supplyTime = await SupplyTime();
        var key = $"landing-insights:county:{fips}:{supplyTime?.Ticks}";
        if (_localCache.TryGet(key, out LandingCountyInsightsModel? cached) && cached is not null)
        {
            return cached;
        }

        var taxonomies = await Taxonomies();
        var rows = await _context.MarketSupply.AsNoTracking().Where(x => x.CountyFips == fips).Select(x => new { x.TaxonomyCode, x.ProviderCount }).ToListAsync();
        var model = new LandingCountyInsightsModel
        {
            CountyFips = fips,
            TopSpecialties = rows
                .Where(x => taxonomies.ByCode.ContainsKey(x.TaxonomyCode))
                .OrderByDescending(x => x.ProviderCount).ThenBy(x => x.TaxonomyCode, StringComparer.Ordinal)
                .Take(TopBarCount)
                .Select(x => new InsightBarModel { Label = taxonomies.ByCode[x.TaxonomyCode].Name, Code = taxonomies.ByCode[x.TaxonomyCode].Slug, Value = x.ProviderCount })
                .ToList(),
            SupplyComputed = rows.Count > 0 ? Local(supplyTime) : null,
        };
        _localCache.GetOrAdd(key, model, InsightsCacheTime);
        return model;
    }

    /// <summary>Active individuals of every field by county, summed in the database from <c>market_supply</c>.</summary>
    private async Task<Dictionary<string, int>> AllFieldsByCounty() =>
        (await _context.MarketSupply.AsNoTracking()
            .GroupBy(x => x.CountyFips)
            .Select(g => new { Fips = g.Key, Count = g.Sum(x => x.ProviderCount) })
            .ToListAsync())
        .ToDictionary(x => x.Fips, x => x.Count, StringComparer.Ordinal);

    private sealed record PopulationIndex(IReadOnlyDictionary<string, int> ByCounty, IReadOnlyDictionary<string, string> Names, int? Year);

    /// <summary>The counties with a population (Census ACS), optionally of one state. A county without a population never gets a rate.</summary>
    private async Task<PopulationIndex> Populations(UsStates.State? state)
    {
        var rows = (await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && x.Population > 0)
            .Select(x => new { x.GeographyCode, Population = x.Population!.Value, x.AreaName, x.SurveyYear })
            .ToListAsync())
            .Where(x => state is null || x.GeographyCode.StartsWith(state.Fips, StringComparison.Ordinal))
            .ToList();
        return new PopulationIndex(
            rows.ToDictionary(x => x.GeographyCode, x => x.Population, StringComparer.Ordinal),
            rows.Where(x => !string.IsNullOrWhiteSpace(x.AreaName)).ToDictionary(x => x.GeographyCode, x => x.AreaName!, StringComparer.Ordinal),
            rows.Count > 0 ? rows.Max(x => x.SurveyYear) : null);
    }

    /// <summary>
    /// The rate of every county with a population (a populated county with no clinician is zero), then counties that have clinicians but no population (no rate).
    /// Nothing at all when there is no count: the page then draws no map.
    /// </summary>
    internal static List<InsightCountyRateModel> CountyRates(IReadOnlyDictionary<string, int> counts, IReadOnlyDictionary<string, int> populations)
    {
        var list = new List<InsightCountyRateModel>();
        foreach (var (fips, people) in populations)
        {
            var count = counts.GetValueOrDefault(fips);
            list.Add(new InsightCountyRateModel { CountyFips = fips, ProviderCount = count, Per100k = Math.Round(count * 100000m / people, 2) });
        }

        foreach (var (fips, count) in counts)
        {
            if (!populations.ContainsKey(fips))
            {
                list.Add(new InsightCountyRateModel { CountyFips = fips, ProviderCount = count, Per100k = null });
            }
        }

        return list.OrderBy(x => x.CountyFips, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Registrations per complete month, oldest first, zero-filled between the first and last month with a row. The month of the compute date is left out because it is
    /// not over. Individuals and organizations are both returned; a page picks the series it draws.
    /// </summary>
    private async Task<List<InsightMonthModel>> Registrations(string code, string state, int months, DateTime? computed)
    {
        if (computed is null)
        {
            return [];
        }

        var lastComplete = new DateTime(computed.Value.Year, computed.Value.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
        var first = lastComplete.AddMonths(-(months - 1));
        var rows = await _context.RegistrationMonth.AsNoTracking()
            .Where(x => x.TaxonomyCode == code && x.State == state && x.Month >= first && x.Month <= lastComplete)
            .Select(x => new { x.Month, x.EntityType, x.Count })
            .ToListAsync();
        if (rows.Count == 0)
        {
            return [];
        }

        var byMonth = rows.GroupBy(x => (x.Month.Year, x.Month.Month)).ToDictionary(g => g.Key, g => g.ToList());
        var list = new List<InsightMonthModel>(months);
        for (var month = first; month <= lastComplete; month = month.AddMonths(1))
        {
            byMonth.TryGetValue((month.Year, month.Month), out var found);
            list.Add(new InsightMonthModel
            {
                Month = new LocalDate(month.Year, month.Month, 1),
                Individuals = found?.Where(x => x.EntityType == NpiEntityTypeConstants.Individual).Sum(x => x.Count) ?? 0,
                Organizations = found?.Where(x => x.EntityType == NpiEntityTypeConstants.Organization).Sum(x => x.Count) ?? 0,
            });
        }

        return list;
    }

    /// <summary>The ten organizations the most active clinicians with this primary taxonomy (in this state, when given) bill Medicare through.</summary>
    private async Task<(List<InsightBarModel> Bars, DateTime? Computed)> BillingOrganizationBars(string code, string? state)
    {
        var pairs =
            from b in _context.ProviderBillingOrganization.AsNoTracking()
            join p in _context.Provider.AsNoTracking() on b.ProviderId equals p.Id
            join t in _context.ProviderTaxonomy.AsNoTracking() on p.Id equals t.ProviderId
            where t.IsPrimary && t.TaxonomyCode == code
                && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate)
                && (state == null || p.PracticeState == state)
            select new { b.OrganizationProviderId, b.ProviderId, b.ComputedTimestamp };
        var ranked = await pairs
            .GroupBy(x => x.OrganizationProviderId)
            .Select(g => new { OrganizationId = g.Key, Count = g.Select(x => x.ProviderId).Distinct().Count(), Computed = g.Max(x => x.ComputedTimestamp) })
            .OrderByDescending(x => x.Count).ThenBy(x => x.OrganizationId)
            .Take(TopBarCount)
            .ToListAsync();
        if (ranked.Count == 0)
        {
            return ([], null);
        }

        var ids = ranked.Select(x => x.OrganizationId).ToList();
        var organizations = await _context.Provider.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => new { x.Id, x.Npi, x.OrganizationName }).ToListAsync();
        var bars = ranked
            .Join(organizations, r => r.OrganizationId, o => o.Id, (r, o) => new InsightBarModel { Label = string.IsNullOrWhiteSpace(o.OrganizationName) ? o.Npi : o.OrganizationName, Code = o.Npi, Value = r.Count })
            .ToList();
        return (bars, ranked.Max(x => x.Computed));
    }
}
