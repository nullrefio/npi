using Microsoft.Extensions.Logging;
using NodaTime;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Market.Services;

public interface IMarketService
{
    /// <summary>The market brief of one specialty (a landing slug) nationally, or in one state, metro area or county. 404 for an unknown slug or area; 422 for more than one area.</summary>
    [QueryMethod("Brief")]
    Task<MarketBriefModel> Get(string slug, MarketAreaQueryModel area);

    /// <summary>The billing organizations of the specialty in the area, ranked by clinicians. The same ranking as the organization leaderboard.</summary>
    [QueryMethod("Employers")]
    Task<PaginatedResponseModel<OrganizationListModel>> Get(string slug, MarketEmployersQueryModel query);

    /// <summary>The specialties the market picker offers, with national counts.</summary>
    [QueryMethod("Specialties")]
    Task<ListItemsModel<MarketSpecialtyModel>> GetSpecialties();

    /// <summary>One county metric across the country for the opportunity map, for a specialty slug or a field (taxonomy group). 404 for an unknown specialty, field or switched-off metric; 422 for neither or both.</summary>
    [QueryMethod("CountyMetric")]
    Task<MarketMetricModel> Get(MarketMetricQueryModel query);
}

/// <summary>
/// The market brief (executive release, V2). Supply, workforce age and new registrations come from the computed <c>market_supply</c> table (county by taxonomy; states
/// and metros are sums of county rows), demand from the Census ACS and HRSA tables, pay from BLS OEWS (metro areas only), Medicare activity from the CMS utilization
/// summary and the billing organizations from the same ranking as the organization leaderboard. <b>Billing is not employment</b>, and area facts describe areas.
/// Briefs are cached an hour, and the cache key carries the compute time of the supply table, so a recompute shows at once.
/// </summary>
[ScopedLifetime]
public class MarketService : ServiceBase, IMarketService
{
    private static readonly TimeSpan BriefCacheTime = TimeSpan.FromHours(1);
    private static readonly TimeSpan SpecialtiesCacheTime = TimeSpan.FromDays(1);
    private const string CachePrefix = "market:";
    internal const int TopOrganizationCount = 10;
    internal const int RetirementExposureYears = 30;

    /// <summary>Counties with fewer residents than this have no rate on the opportunity map: a handful of clinicians in a tiny county says nothing.</summary>
    internal const int MetricPopulationFloor = 5000;

    /// <summary>Shares (retirement exposure, licensed in 3+ states) need at least this many clinicians in the county.</summary>
    internal const int MetricMinimumClinicians = 5;

    /// <summary>Recruiter signal: licensed in at least this many states counts as ready for locum work.</summary>
    internal const int LocumReadyMinStates = 3;

    private readonly ILandingService _landingService;
    private readonly IOrganizationService _organizationService;
    private readonly FeatureSettings _features;

    public MarketService(IServiceConfiguration serviceConfiguration, ILandingService landingService, IOrganizationService organizationService, FeatureSettings features)
        : base(serviceConfiguration)
    {
        _features = features.ThrowIfArgumentNull();
        _landingService = landingService.ThrowIfArgumentNull();
        _organizationService = organizationService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<MarketSpecialtyModel>> GetSpecialties()
    {
        var supplyTime = await SupplyTime();
        var key = $"{CachePrefix}specialties:{supplyTime?.Ticks}";
        if (_localCache.TryGet(key, out ListItemsModel<MarketSpecialtyModel>? cached) && cached is not null)
        {
            return cached;
        }

        var totals = await _context.MarketSupply.AsNoTracking()
            .GroupBy(x => x.TaxonomyCode)
            .Select(g => new { Code = g.Key, Count = g.Sum(x => x.ProviderCount) })
            .ToListAsync();
        var specialties = await _landingService.SpecialtiesByCode();
        var model = new ListItemsModel<MarketSpecialtyModel>
        {
            Items = totals
                .Where(x => x.Count > 0 && specialties.ContainsKey(x.Code))
                .Select(x => new MarketSpecialtyModel { Slug = specialties[x.Code].Slug, Name = specialties[x.Code].Name, ProviderCount = x.Count })
                .OrderBy(x => x.Name, StringComparer.Ordinal)
                .ToList(),
        };
        _localCache.GetOrAdd(key, model, SpecialtiesCacheTime);
        return model;
    }

    public async Task<PaginatedResponseModel<OrganizationListModel>> Get(string slug, MarketEmployersQueryModel query)
    {
        query.Validate();
        var specialty = await _landingService.FindSpecialty(slug);
        await ResolveArea(query.State, query.Cbsa, query.County);
        return await _organizationService.Get(new OrganizationLeaderboardQueryModel
        {
            TaxonomyCode = specialty.TaxonomyCode,
            State = query.State,
            CbsaCode = query.Cbsa,
            CountyFips = query.County,
            Order = query.Order,
            PageNumber = query.PageNumber,
            PageSize = query.PageSize,
        });
    }

    public async Task<MarketBriefModel> Get(string slug, MarketAreaQueryModel areaQuery)
    {
        areaQuery.Validate();
        var specialty = await _landingService.FindSpecialty(slug);
        var area = await ResolveArea(areaQuery.State, areaQuery.Cbsa, areaQuery.County);
        var supplyTime = await SupplyTime();
        var key = $"{CachePrefix}brief:{specialty.TaxonomyCode}:{area.Level}:{area.Code}:{supplyTime?.Ticks}";
        if (_localCache.TryGet(key, out MarketBriefModel? cached) && cached is not null)
        {
            return cached;
        }

        var populations = await Populations();
        var model = new MarketBriefModel { Specialty = specialty, Area = area.ToModel(populations.Values.Count(area.Contains)) };
        if (supplyTime is not null)
        {
            var rows = await _context.MarketSupply.AsNoTracking().Where(x => x.TaxonomyCode == specialty.TaxonomyCode).ToListAsync();
            var inArea = rows.Where(x => area.Contains(x.CountyFips)).ToList();
            model.Supply = Supply(area, rows, inArea, populations, supplyTime.Value);
            model.Age = Age(inArea, supplyTime.Value);
            model.Pipeline = Pipeline(inArea, supplyTime.Value);
        }

        model.Demand = await Demand(area, specialty, populations);
        model.Pay = await Pay(area, specialty);
        var degraded = false;
        model.Medicare = await Optional("Medicare", slug, area, () => Medicare(area, specialty), () => degraded = true);
        model.Billing = await Optional("Billing", slug, area, () => Billing(area, specialty), () => degraded = true);

        // A brief missing a section because its query timed out is not cached: the next request tries again instead of serving the gap for an hour.
        if (!degraded)
        {
            _localCache.GetOrAdd(key, model, BriefCacheTime);
        }

        return model;
    }

    public async Task<MarketMetricModel> Get(MarketMetricQueryModel query)
    {
        query.Validate();
        if (query.Metric == MarketMetricConstants.LocumReadyShare && !_features.RecruiterSignals)
        {
            throw new EntityNotFoundException($"market:metric:{query.Metric}");
        }

        string name;
        string? slug = null;
        string? group = null;
        IReadOnlyCollection<string> codes;
        if (!string.IsNullOrEmpty(query.Slug))
        {
            var specialty = await _landingService.FindSpecialty(query.Slug);
            slug = query.Slug;
            name = specialty.Name;
            codes = [specialty.TaxonomyCode];
        }
        else
        {
            group = TaxonomyGroups.All.FirstOrDefault(x => string.Equals(x, query.Group!.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new EntityNotFoundException($"market:group:{query.Group}");
            name = group;
            var taxonomies = await _context.Taxonomy.AsNoTracking().Select(x => new { x.Code, x.Classification, x.Specialization }).ToListAsync();
            codes = taxonomies.Where(x => TaxonomyGroups.Find(x.Classification, x.Specialization) == group).Select(x => x.Code).Distinct().ToList();
        }

        var supplyTime = await SupplyTime();
        var key = $"{CachePrefix}metric:{(int)query.Metric}:{slug ?? group}:{supplyTime?.Ticks}";
        if (_localCache.TryGet(key, out MarketMetricModel? cached) && cached is not null)
        {
            return cached;
        }

        var model = new MarketMetricModel
        {
            Metric = query.Metric,
            Slug = slug,
            Group = group,
            Name = name,
            PopulationFloor = MetricPopulationFloor,
            MinimumClinicians = MetricMinimumClinicians,
            AsOf = Local(supplyTime),
            Source = query.Metric == MarketMetricConstants.LocumReadyShare ? MarketSources.Signals : MarketSources.Metric,
        };
        if (supplyTime is not null)
        {
            var populations = await Populations();
            var rows = await _context.MarketSupply.AsNoTracking().Where(x => codes.Contains(x.TaxonomyCode)).ToListAsync();
            var counties = rows.GroupBy(x => x.CountyFips, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => new CountyTotals(g.Sum(x => x.ProviderCount), g.Sum(x => x.KnownGraduationYearCount),
                    g.Sum(x => x.Years30To39) + g.Sum(x => x.Years40Plus), g.Sum(x => x.NewNpiLast365Days)), StringComparer.Ordinal);
            var people = populations.Values.Sum(x => (long)x.Population);
            var national = people > 0
                ? Math.Round(populations.Keys.Sum(f => counties.TryGetValue(f, out var t) ? (long)t.Count : 0) * 100000m / people, 2)
                : (decimal?)null;
            model.NationalPer100k = national;

            var locum = query.Metric == MarketMetricConstants.LocumReadyShare ? await LocumReadyCounts(codes) : new Dictionary<string, int>(StringComparer.Ordinal);
            var fipsList = populations.Keys.Concat(counties.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
            foreach (var fips in fipsList)
            {
                counties.TryGetValue(fips, out var totals);
                totals ??= new CountyTotals(0, 0, 0, 0);
                populations.TryGetValue(fips, out var facts);
                var population = facts?.Population;
                decimal? rate = population >= MetricPopulationFloor ? totals.Count * 100000m / population : null;
                decimal? value = query.Metric switch
                {
                    MarketMetricConstants.SupplyPer100k => rate is null ? null : Math.Round(rate.Value, 2),
                    MarketMetricConstants.NewNpiPer100k => population >= MetricPopulationFloor ? Math.Round(totals.New365 * 100000m / population.Value, 2) : null,
                    MarketMetricConstants.SupplyGap => rate is null || national is not > 0 ? null : Math.Round(rate.Value / national.Value * 100m, 1),
                    MarketMetricConstants.RetirementExposure => totals.Count >= MetricMinimumClinicians && totals.Known > 0 ? Math.Round(totals.Old / (decimal)totals.Known, 4) : null,
                    MarketMetricConstants.LocumReadyShare => totals.Count >= MetricMinimumClinicians ? Math.Round(locum.GetValueOrDefault(fips) / (decimal)totals.Count, 4) : null,
                    _ => null,
                };
                model.Counties.Add(new MarketMetricCountyModel { CountyFips = fips, Value = value, ProviderCount = totals.Count, Population = population });
            }
        }

        _localCache.GetOrAdd(key, model, BriefCacheTime);
        return model;
    }

    private sealed record CountyTotals(int Count, int Known, int Old, int New365);

    /// <summary>The clinicians licensed in <see cref="LocumReadyMinStates"/> or more states per county, by the same rule as the supply table (active individuals, primary taxonomy, practice ZIP).</summary>
    private async Task<Dictionary<string, int>> LocumReadyCounts(IReadOnlyCollection<string> codes)
    {
        var rows = await (
            from signal in _context.ProviderSignal.AsNoTracking()
            where signal.LicenseStateCount >= LocumReadyMinStates
            join provider in _context.Provider.AsNoTracking() on signal.ProviderId equals provider.Id
            where provider.EntityType == NpiEntityTypeConstants.Individual && (provider.DeactivationDate == null || provider.ReactivationDate > provider.DeactivationDate)
            join zip in _context.ZipCounty.AsNoTracking() on provider.PracticePostalCode5 equals zip.Zip5
            where _context.ProviderTaxonomy.Any(t => t.ProviderId == provider.Id && t.IsPrimary && codes.Contains(t.TaxonomyCode))
            group provider by zip.CountyFips into g
            select new { Fips = g.Key, Count = g.Count() }).ToListAsync();
        return rows.ToDictionary(x => x.Fips, x => x.Count, StringComparer.Ordinal);
    }

    private async Task<DateTime?> SupplyTime() =>
        await _context.MarketSupply.AsNoTracking().OrderByDescending(x => x.ComputedTimestamp).Select(x => (DateTime?)x.ComputedTimestamp).FirstOrDefaultAsync();

    private static LocalDateTime? Local(DateTime? value) => value?.ToLocalDateTime();

    /// <summary>The area asked for, or 404 when the state, metro area or county does not exist in our data. National when nothing is asked for.</summary>
    private async Task<MarketArea> ResolveArea(string? state, string? cbsa, string? county)
    {
        if (!string.IsNullOrEmpty(state))
        {
            var found = UsStates.Find(state) ?? throw new EntityNotFoundException($"market:state:{state}");
            return new MarketArea("State", found.Code, found.Name, found.Code, null, found.Fips, null);
        }

        if (!string.IsNullOrEmpty(cbsa))
        {
            var rows = await _context.CountyCbsa.AsNoTracking().Where(x => x.CbsaCode == cbsa).Select(x => new { x.CountyFips, x.CbsaTitle, x.MetroType }).ToListAsync();
            if (rows.Count == 0)
            {
                throw new EntityNotFoundException($"market:cbsa:{cbsa}");
            }

            return new MarketArea("Metro", cbsa, rows[0].CbsaTitle, null, rows.Select(x => x.CountyFips).ToList(), null, rows[0].MetroType == CbsaMetroTypeConstants.Metro ? cbsa : null);
        }

        if (!string.IsNullOrEmpty(county))
        {
            var name = await _context.AreaDemographics.AsNoTracking()
                .Where(x => x.GeographyType == AreaGeographyConstants.County && x.GeographyCode == county)
                .Select(x => x.AreaName).FirstOrDefaultAsync()
                ?? await _context.ZipCounty.AsNoTracking().Where(x => x.CountyFips == county).Select(x => x.CountyName).FirstOrDefaultAsync();
            if (name is null && !await _context.ZipCounty.AsNoTracking().AnyAsync(x => x.CountyFips == county))
            {
                throw new EntityNotFoundException($"market:county:{county}");
            }

            var metro = await _context.CountyCbsa.AsNoTracking().Where(x => x.CountyFips == county && x.MetroType == CbsaMetroTypeConstants.Metro).Select(x => x.CbsaCode).FirstOrDefaultAsync();
            return new MarketArea("County", county, name ?? county, UsStates.All.FirstOrDefault(s => s.Fips == county[..2])?.Code, [county], null, metro);
        }

        return new MarketArea("National", null, "United States", null, null, null, null);
    }

    /// <summary>The counties with a Census population, by FIPS.</summary>
    private async Task<Dictionary<string, CountyFacts>> Populations() =>
        (await _context.AreaDemographics.AsNoTracking()
            .Where(x => x.GeographyType == AreaGeographyConstants.County && x.Population > 0)
            .Select(x => new CountyFacts(x.GeographyCode, x.Population!.Value, x.SurveyYear, x.Percent65Plus, x.PercentUninsured, x.MedianHouseholdIncome))
            .ToListAsync())
        .ToDictionary(x => x.Fips, StringComparer.Ordinal);

    private static decimal? Rate(IReadOnlyCollection<DbEntity.MarketSupply> rows, Dictionary<string, CountyFacts> populations, Func<string, bool> inArea)
    {
        var people = populations.Values.Where(x => inArea(x.Fips)).Sum(x => (long)x.Population);
        if (people <= 0)
        {
            return null;
        }

        var count = rows.Where(x => populations.ContainsKey(x.CountyFips) && inArea(x.CountyFips)).Sum(x => (long)x.ProviderCount);
        return Math.Round(count * 100000m / people, 2);
    }

    private static MarketSupplySectionModel Supply(MarketArea area, List<DbEntity.MarketSupply> all, List<DbEntity.MarketSupply> inArea, Dictionary<string, CountyFacts> populations, DateTime computed)
    {
        var areaPeople = populations.Values.Where(x => area.Contains(x.Fips)).ToList();
        var statePrefix = area.State is null ? null : UsStates.Find(area.State)?.Fips;
        return new MarketSupplySectionModel
        {
            ProviderCount = inArea.Sum(x => x.ProviderCount),
            Population = areaPeople.Count > 0 ? areaPeople.Sum(x => (long)x.Population) : null,
            Per100k = Rate(inArea, populations, area.Contains),
            StatePer100k = statePrefix is null ? null : Rate(all, populations, fips => fips.StartsWith(statePrefix, StringComparison.Ordinal)),
            NationalPer100k = Rate(all, populations, _ => true),
            CountiesWithSupply = inArea.Count(x => x.ProviderCount > 0),
            CountiesWithPopulation = areaPeople.Count,
            PopulationYear = areaPeople.Count > 0 ? areaPeople.Max(x => x.SurveyYear) : null,
            AsOf = Local(computed),
            Source = MarketSources.Supply,
        };
    }

    private static MarketAgeSectionModel Age(List<DbEntity.MarketSupply> rows, DateTime computed)
    {
        var total = rows.Sum(x => x.ProviderCount);
        var known = rows.Sum(x => x.KnownGraduationYearCount);
        var old = rows.Sum(x => x.Years30To39) + rows.Sum(x => x.Years40Plus);
        return new MarketAgeSectionModel
        {
            ProviderCount = total,
            KnownGraduationYearCount = known,
            Years0To9 = rows.Sum(x => x.Years0To9),
            Years10To19 = rows.Sum(x => x.Years10To19),
            Years20To29 = rows.Sum(x => x.Years20To29),
            Years30To39 = rows.Sum(x => x.Years30To39),
            Years40Plus = rows.Sum(x => x.Years40Plus),
            Unknown = Math.Max(0, total - known),
            RetirementExposure = known > 0 ? Math.Round(old / (decimal)known, 4) : null,
            KnownShare = total > 0 ? Math.Round(known / (decimal)total, 4) : null,
            AsOf = Local(computed),
            Source = MarketSources.Age,
        };
    }

    private static MarketPipelineSectionModel Pipeline(List<DbEntity.MarketSupply> rows, DateTime computed)
    {
        var total = rows.Sum(x => x.ProviderCount);
        var recent = rows.Sum(x => x.NewNpiLast365Days);
        return new MarketPipelineSectionModel
        {
            NewNpiLast90Days = rows.Sum(x => x.NewNpiLast90Days),
            NewNpiLast12Months = recent,
            NewShare = total > 0 ? Math.Round(recent / (decimal)total, 4) : null,
            AsOf = Local(computed),
            Source = MarketSources.Pipeline,
        };
    }

    /// <summary>The HRSA discipline whose designations bear on the specialty's field, or null when the field has none.</summary>
    internal static HpsaDisciplineConstants? Discipline(LandingSpecialtyModel specialty) =>
        TaxonomyGroups.Find(specialty.Classification, specialty.Specialization) switch
        {
            TaxonomyGroups.PrimaryCare or TaxonomyGroups.NursePractitioners or TaxonomyGroups.PhysicianAssistants => HpsaDisciplineConstants.PrimaryCare,
            TaxonomyGroups.Psychiatry => HpsaDisciplineConstants.MentalHealth,
            TaxonomyGroups.Dentistry => HpsaDisciplineConstants.Dental,
            _ => null,
        };

    private async Task<MarketDemandSectionModel?> Demand(MarketArea area, LandingSpecialtyModel specialty, Dictionary<string, CountyFacts> populations)
    {
        var counties = populations.Values.Where(x => area.Contains(x.Fips)).ToList();
        var model = new MarketDemandSectionModel();
        if (counties.Count > 0)
        {
            var people = counties.Sum(x => (long)x.Population);
            model.Population = people;
            model.SurveyYear = counties.Max(x => x.SurveyYear);
            model.Percent65Plus = WeightedAverage(counties, x => x.Percent65Plus);
            model.PercentUninsured = WeightedAverage(counties, x => x.PercentUninsured);
            var income = WeightedAverage(counties, x => x.MedianHouseholdIncome);
            model.MedianHouseholdIncome = income is null ? null : (int)Math.Round(income.Value);
            model.MedianHouseholdIncomeIsAverage = counties.Count > 1;
        }

        var discipline = Discipline(specialty);
        if (discipline is not null)
        {
            model.DesignationDiscipline = discipline.Value.ToString();
            var hpsa = await _context.ShortageArea.AsNoTracking()
                .Where(x => x.Discipline == discipline.Value && x.Status == HpsaStatusConstants.Designated && x.DesignationType != HpsaDesignationTypeConstants.Facility)
                .Select(x => x.CountyFips).Distinct().ToListAsync();
            model.HpsaCounties = hpsa.Count(area.Contains);
        }

        var mua = await _context.UnderservedArea.AsNoTracking().Where(x => x.Status == "Designated").Select(x => x.CountyFips).Distinct().ToListAsync();
        model.MuaCounties = mua.Count(area.Contains);
        model.HealthCenterSites = await HealthCenterSites(area);
        var designationTime = await _context.ShortageArea.AsNoTracking().OrderByDescending(x => x.ModifiedTimestamp).Select(x => (DateTime?)x.ModifiedTimestamp).FirstOrDefaultAsync();
        model.AsOf = Local(designationTime);
        model.Source = MarketSources.Demand;
        return counties.Count == 0 && model.MuaCounties == 0 && model.HealthCenterSites == 0 && (model.HpsaCounties ?? 0) == 0 ? null : model;
    }

    private static decimal? WeightedAverage(List<CountyFacts> counties, Func<CountyFacts, decimal?> value)
    {
        var known = counties.Where(x => value(x) is not null).ToList();
        var weight = known.Sum(x => (decimal)x.Population);
        return weight > 0 ? Math.Round(known.Sum(x => value(x)!.Value * x.Population) / weight, 2) : null;
    }

    private async Task<int> HealthCenterSites(MarketArea area)
    {
        var sites = await _context.HealthCenterSite.AsNoTracking().Select(x => new { x.Zip5, x.State }).ToListAsync();
        if (area.Level == "National")
        {
            return sites.Count;
        }

        if (area.Level == "State")
        {
            return sites.Count(x => string.Equals(x.State, area.State, StringComparison.OrdinalIgnoreCase));
        }

        var zips = (await ZipsOf(area.Counties!)).ToHashSet(StringComparer.Ordinal);
        return sites.Count(x => x.Zip5 is not null && zips.Contains(x.Zip5));
    }

    private async Task<List<string>> ZipsOf(IReadOnlyCollection<string> counties)
    {
        var list = counties.ToList();
        return await _context.ZipCounty.AsNoTracking().Where(x => list.Contains(x.CountyFips)).Select(x => x.Zip5).Distinct().ToListAsync();
    }

    private sealed record ScalarBox<T>(T? Value);

    /// <summary>
    /// A "latest value" of a large table (the newest Medicare year, the billing compute time). Both are full scans of a table with millions of rows, and neither
    /// changes between imports, so they are read once an hour instead of on every uncached brief.
    /// </summary>
    private async Task<T?> Cached<T>(string name, Func<Task<T?>> read)
    {
        var key = $"{CachePrefix}scalar:{name}";
        if (_localCache.TryGet(key, out ScalarBox<T>? cached) && cached is not null)
        {
            return cached.Value;
        }

        var value = await read();
        _localCache.GetOrAdd(key, new ScalarBox<T>(value), BriefCacheTime);
        return value;
    }

    /// <summary>
    /// Runs one of the heavy optional sections (Medicare, billing). A database timeout there (national briefs of the largest specialties scan the most rows) leaves the
    /// section out, the same as "no data", rather than failing the whole brief with a 500; the caller must not cache that brief.
    /// </summary>
    private async Task<T?> Optional<T>(string section, string slug, MarketArea area, Func<Task<T?>> load, Action markDegraded) where T : class
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (IsTimeout(ex))
        {
            markDegraded();
            LoggerFactory.CreateLogger(nameof(MarketService)).LogWarning(ex, "Market brief section {Section} timed out for {Slug} in {Level} {Code}; served without it", section, slug, area.Level, area.Code);
            return null;
        }
    }

    internal static bool IsTimeout(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
        {
            if (e is TimeoutException || (e is Npgsql.NpgsqlException { InnerException: TimeoutException }) || (e is Npgsql.PostgresException { SqlState: "57014" }))
            {
                return true;
            }

            if (e.InnerException is null)
            {
                break;
            }
        }

        return false;
    }

    private async Task<MarketPaySectionModel?> Pay(MarketArea area, LandingSpecialtyModel specialty)
    {
        var occupation = TaxonomyOccupations.Find(specialty.Classification, specialty.Specialization);
        if (occupation is null || area.MetroCode is null)
        {
            return null;
        }

        var wage = await _context.OccupationWage.AsNoTracking()
            .Where(x => x.AreaCode == area.MetroCode && x.SocCode == occupation.SocCode)
            .OrderByDescending(x => x.Year)
            .FirstOrDefaultAsync();
        if (wage is null || (wage.HourlyMedian is null && wage.AnnualMedian is null && wage.AnnualP10 is null && wage.AnnualP90 is null))
        {
            return null;
        }

        return new MarketPaySectionModel
        {
            SocCode = wage.SocCode,
            OccupationTitle = wage.OccupationTitle ?? occupation.Title,
            AreaName = wage.AreaName,
            Year = wage.Year,
            Employment = wage.Employment,
            HourlyMedian = wage.HourlyMedian,
            AnnualP10 = wage.AnnualP10,
            AnnualP25 = wage.AnnualP25,
            AnnualMedian = wage.AnnualMedian,
            AnnualP75 = wage.AnnualP75,
            AnnualP90 = wage.AnnualP90,
            Source = MarketSources.Pay,
        };
    }

    private async Task<MarketMedicareSectionModel?> Medicare(MarketArea area, LandingSpecialtyModel specialty)
    {
        var year = await Cached("medicare-year", () => _context.ProviderPracticeSummary.AsNoTracking().Select(x => (int?)x.DataYear).MaxAsync());
        if (year is null)
        {
            return null;
        }

        var code = specialty.TaxonomyCode;
        var rows =
            from s in _context.ProviderPracticeSummary.AsNoTracking()
            join p in _context.Provider.AsNoTracking() on s.ProviderId equals p.Id
            where s.DataYear == year && p.EntityType == NpiEntityTypeConstants.Individual && p.PrimaryTaxonomyCode == code
                && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate)
            select new { p.PracticeState, p.PracticePostalCode5, s.MedicareServices, s.MedicareBeneficiaries };
        if (area.Level == "State")
        {
            var state = area.State!;
            rows = rows.Where(x => x.PracticeState == state);
        }
        else if (area.Counties is not null)
        {
            var zips = await ZipsOf(area.Counties);
            rows = rows.Where(x => zips.Contains(x.PracticePostalCode5!));
        }

        var sums = await rows
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Providers = g.Count(),
                WithServices = g.Count(x => x.MedicareServices != null),
                Services = g.Sum(x => x.MedicareServices),
                WithBeneficiaries = g.Count(x => x.MedicareBeneficiaries != null),
                Beneficiaries = g.Sum(x => (long?)x.MedicareBeneficiaries),
            })
            .FirstOrDefaultAsync();
        if (sums is null || sums.Providers == 0)
        {
            return null;
        }

        return new MarketMedicareSectionModel
        {
            DataYear = year.Value,
            ProviderCount = sums.Providers,
            Services = sums.WithServices > 0 ? sums.Services : null,
            Beneficiaries = sums.WithBeneficiaries > 0 ? sums.Beneficiaries : null,
            Source = MarketSources.Medicare,
        };
    }

    private async Task<MarketBillingSectionModel?> Billing(MarketArea area, LandingSpecialtyModel specialty)
    {
        var page = await _organizationService.Get(new OrganizationLeaderboardQueryModel
        {
            TaxonomyCode = specialty.TaxonomyCode,
            State = area.Level == "State" ? area.State : null,
            CbsaCode = area.Level == "Metro" ? area.Code : null,
            CountyFips = area.Level == "County" ? area.Code : null,
            PageSize = TopOrganizationCount,
        });
        if (page.Items.Count == 0)
        {
            return null;
        }

        var computed = await Cached("billing-computed", () => _context.ProviderBillingOrganization.AsNoTracking().OrderByDescending(x => x.ComputedTimestamp).Select(x => (DateTime?)x.ComputedTimestamp).FirstOrDefaultAsync());
        return new MarketBillingSectionModel { Organizations = page.Items.ToList(), AsOf = Local(computed), Source = MarketSources.Billing };
    }
}
