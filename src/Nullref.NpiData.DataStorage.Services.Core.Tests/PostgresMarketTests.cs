using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The market brief (executive release, V2) on PostgreSQL, where the case-insensitive collation, the ZIP lists and the grouping behave unlike the in-memory provider:
/// the brief at all four area levels, the employers ranking equal to the organization leaderboard, and the market sitemap section. Empties the provider tables, so it
/// needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresMarketTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy, public.provider_signal, public.provider_change, public.market_supply, public.landing_specialty_area, public.landing_city CASCADE";

    [PostgresFact]
    public async Task Market_OnPostgres_BriefAtEveryLevel_EmployersEqualTheLeaderboard_AndTheSitemap()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        var computed = DateTime.UtcNow;
        context.MarketSupply.Add(new DbEntity.MarketSupply { CountyFips = "13121", TaxonomyCode = "207Q00000X", ProviderCount = 10, KnownGraduationYearCount = 4, Years40Plus = 1, Years0To9 = 3, NewNpiLast365Days = 2, ComputedTimestamp = computed });
        context.MarketSupply.Add(new DbEntity.MarketSupply { CountyFips = "48453", TaxonomyCode = "207Q00000X", ProviderCount = 7, ComputedTimestamp = computed });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var landing = new LandingService(configuration);
        var organizations = new OrganizationService(configuration, new TaxonomyService(configuration), new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new Features.Area.Services.AreaService(configuration), new Features.FeeSchedule.Services.FeeScheduleService(configuration), new FeatureSettings()));
        var market = new MarketService(configuration, landing, organizations, new FeatureSettings());

        var national = await market.Get("family-medicine", new MarketAreaQueryModel());
        var state = await market.Get("family-medicine", new MarketAreaQueryModel { State = "ga" });
        var metro = await market.Get("family-medicine", new MarketAreaQueryModel { Cbsa = "12060" });
        var county = await market.Get("family-medicine", new MarketAreaQueryModel { County = "13121" });

        Assert.Equal(17, national.Supply!.ProviderCount);
        Assert.Equal(10, state.Supply!.ProviderCount);
        Assert.Equal(10, metro.Supply!.ProviderCount);
        Assert.Equal(10, county.Supply!.ProviderCount);
        Assert.Equal(0.25m, county.Age!.RetirementExposure);
        Assert.Equal(2, county.Pipeline!.NewNpiLast12Months);
        Assert.Equal(1, state.Medicare!.ProviderCount);
        Assert.Equal(1980, state.Medicare.Services);
        Assert.Equal(MockNpis.GeneralHospital, county.Billing!.Organizations[0].Npi);

        foreach (var area in new[] { new MarketEmployersQueryModel(), new MarketEmployersQueryModel { State = "GA" }, new MarketEmployersQueryModel { Cbsa = "12060" }, new MarketEmployersQueryModel { County = "13121" } })
        {
            var employers = await market.Get("family-medicine", area);
            var board = await organizations.Get(new OrganizationLeaderboardQueryModel { TaxonomyCode = "207Q00000X", State = area.State, CbsaCode = area.Cbsa, CountyFips = area.County });
            Assert.Equal(board.Items.Select(x => (x.Npi, x.ClinicianCount)), employers.Items.Select(x => (x.Npi, x.ClinicianCount)));
        }

        var travis = await market.Get("family-medicine", new MarketEmployersQueryModel { County = "48453" });
        Assert.Empty(travis.Items);

        var specialties = await market.GetSpecialties();
        Assert.Equal(17, specialties.Items.Single(x => x.Slug == "family-medicine").ProviderCount);

        var sitemap = new SitemapService(configuration, landing, new SiteSettings());
        Assert.Equal(["/market/family-medicine", "/market/family-medicine/ga", "/market/family-medicine/tx"], (await sitemap.GetPage("market", 1)).Urls.Select(x => x.Path));
    }

    [PostgresFact]
    public async Task Metric_OnPostgres_ComputesEveryMetric_AndTheLocumJoin()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        var computed = DateTime.UtcNow;
        context.MarketSupply.Add(new DbEntity.MarketSupply { CountyFips = "13121", TaxonomyCode = "207Q00000X", ProviderCount = 10, KnownGraduationYearCount = 4, Years40Plus = 2, Years0To9 = 2, NewNpiLast365Days = 2, ComputedTimestamp = computed });
        context.MarketSupply.Add(new DbEntity.MarketSupply { CountyFips = "48453", TaxonomyCode = "207Q00000X", ProviderCount = 7, ComputedTimestamp = computed });
        var jane = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        context.ProviderSignal.Add(new DbEntity.ProviderSignal { ProviderId = jane, LicenseStateCount = 4, ComputedTimestamp = computed });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var landing = new LandingService(configuration);
        var organizations = new OrganizationService(configuration, new TaxonomyService(configuration), new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new Features.Area.Services.AreaService(configuration), new Features.FeeSchedule.Services.FeeScheduleService(configuration), new FeatureSettings()));
        var market = new MarketService(configuration, landing, organizations, new FeatureSettings { RecruiterSignals = true });

        foreach (var metric in new[] { MarketMetricConstants.SupplyPer100k, MarketMetricConstants.RetirementExposure, MarketMetricConstants.NewNpiPer100k, MarketMetricConstants.SupplyGap })
        {
            var byGroup = await market.Get(new MarketMetricQueryModel { Metric = metric, Group = "Primary care" });
            var bySlug = await market.Get(new MarketMetricQueryModel { Metric = metric, Slug = "family-medicine" });
            Assert.Equal(byGroup.Counties.Single(x => x.CountyFips == "13121").Value, bySlug.Counties.Single(x => x.CountyFips == "13121").Value);
        }

        var locum = await market.Get(new MarketMetricQueryModel { Metric = MarketMetricConstants.LocumReadyShare, Slug = "family-medicine" });
        Assert.Equal(0.1m, locum.Counties.Single(x => x.CountyFips == "13121").Value);
        Assert.Equal(0m, locum.Counties.Single(x => x.CountyFips == "48453").Value);
    }
}
