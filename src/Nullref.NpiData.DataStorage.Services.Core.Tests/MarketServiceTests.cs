using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.Infrastructure;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The market brief (executive release, V2). The mock data has Fulton, Travis and Cook counties with a Census population, an Atlanta metro area with BLS pay for
/// nurse practitioners and physical therapists, and two clinicians (SMITH Jane in family medicine, PATEL Anil) who bill through GENERAL HOSPITAL OF ATLANTA.
/// The tests add the <c>market_supply</c> rows, because the importer computes them.
/// </summary>
public class MarketServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private const string FamilyMedicine = "207Q00000X";
    private const string NursePractitioner = "363L00000X";
    private static readonly DateTime Computed = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private MarketService Service(bool signals = false)
    {
        var landing = GetService<LandingService>();
        var organizations = GetService<OrganizationService>(GetService<TaxonomyService>(), ProviderService());
        return GetService<MarketService>(landing, organizations, new FeatureSettings { RecruiterSignals = signals });
    }

    private async Task<string> Slug(string code) => (await GetService<LandingService>().SpecialtiesByCode())[code].Slug;

    private void Supply(string county, string code, int count, int known = 0, int years30To39 = 0, int years40Plus = 0, int new365 = 0, int new90 = 0)
    {
        context.MarketSupply.Add(new DbEntity.MarketSupply
        {
            CountyFips = county, TaxonomyCode = code, ProviderCount = count, KnownGraduationYearCount = known, Years0To9 = known - years30To39 - years40Plus,
            Years30To39 = years30To39, Years40Plus = years40Plus, NewNpiLast365Days = new365, NewNpiLast90Days = new90, ComputedTimestamp = Computed,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private static MarketAreaQueryModel Area(string? state = null, string? cbsa = null, string? county = null) => new() { State = state, Cbsa = cbsa, County = county };

    [Fact]
    public void IsTimeout_RecognizesDatabaseTimeouts_AndNothingElse()
    {
        Assert.True(MarketService.IsTimeout(new TimeoutException()));
        Assert.True(MarketService.IsTimeout(new InvalidOperationException("outer", new Npgsql.NpgsqlException("Exception while reading from stream", new TimeoutException()))));
        Assert.True(MarketService.IsTimeout(new Npgsql.PostgresException("canceling statement due to statement timeout", "ERROR", "ERROR", "57014")));
        Assert.False(MarketService.IsTimeout(new InvalidOperationException("boom")));
        Assert.False(MarketService.IsTimeout(new Npgsql.PostgresException("syntax error", "ERROR", "ERROR", "42601")));
    }

    [Fact]
    public async Task Brief_NoComputedSupply_HasNoSupplySectionsButIsNotAnError()
    {
        var model = await Service().Get(await Slug(FamilyMedicine), Area());

        Assert.Equal("National", model.Area.Level);
        Assert.Null(model.Supply);
        Assert.Null(model.Age);
        Assert.Null(model.Pipeline);
    }

    [Fact]
    public async Task Brief_UnknownSlugOrArea_IsNotFound()
    {
        var slug = await Slug(FamilyMedicine);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("underwater-basket-weaving", Area()));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(slug, Area(state: "ZZ")));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(slug, Area(cbsa: "99999")));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(slug, Area(county: "99999")));
    }

    [Fact]
    public async Task Brief_MoreThanOneArea_IsAValidationError()
    {
        var slug = await Slug(FamilyMedicine);

        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(slug, Area(state: "GA", county: "13121")));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(slug, Area(cbsa: "12060", county: "13121")));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(slug, Area(cbsa: "1206")));
    }

    [Fact]
    public async Task Brief_National_SumsTheCountiesAndComparesPerHundredThousand()
    {
        Supply("13121", FamilyMedicine, 10, known: 8, years30To39: 2, years40Plus: 2, new365: 3, new90: 1);
        Supply("13089", FamilyMedicine, 5, known: 5, years30To39: 1);
        Supply("48453", FamilyMedicine, 7, known: 4, years40Plus: 1, new365: 1);
        Supply("13121", NursePractitioner, 99);

        var model = await Service().Get(await Slug(FamilyMedicine), Area());

        Assert.Equal(22, model.Supply!.ProviderCount);
        var people = await context.AreaDemographics.Where(x => x.Population > 0).SumAsync(x => (long)x.Population!.Value);
        Assert.Equal(people, model.Supply.Population);
        // Dekalb (13089) has no population in the fixture, so its five clinicians are in the count but not in the rate.
        Assert.Equal(Math.Round(17 * 100000m / people, 2), model.Supply.Per100k);
        Assert.Equal(model.Supply.Per100k, model.Supply.NationalPer100k);
        Assert.Null(model.Supply.StatePer100k);
        Assert.Equal(3, model.Supply.CountiesWithSupply);
        Assert.Equal(2023, model.Supply.PopulationYear);
        Assert.NotNull(model.Supply.AsOf);
        Assert.False(string.IsNullOrWhiteSpace(model.Supply.Source));

        Assert.Equal(17, model.Age!.KnownGraduationYearCount);
        Assert.Equal(5, model.Age.Unknown);
        Assert.Equal(3, model.Age.Years30To39);
        Assert.Equal(3, model.Age.Years40Plus);
        Assert.Equal(Math.Round(6 / 17m, 4), model.Age.RetirementExposure);
        Assert.Equal(Math.Round(17 / 22m, 4), model.Age.KnownShare);

        Assert.Equal(4, model.Pipeline!.NewNpiLast12Months);
        Assert.Equal(1, model.Pipeline.NewNpiLast90Days);
    }

    [Fact]
    public async Task Brief_AState_UsesItsCountiesAndTheStateRate()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("48453", FamilyMedicine, 7);

        var model = await Service().Get(await Slug(FamilyMedicine), Area(state: "ga"));

        Assert.Equal("State", model.Area.Level);
        Assert.Equal("GA", model.Area.Code);
        Assert.Equal(10, model.Supply!.ProviderCount);
        Assert.Equal(1_066_710, model.Supply.Population);
        Assert.Equal(model.Supply.Per100k, model.Supply.StatePer100k);
        Assert.NotEqual(model.Supply.Per100k, model.Supply.NationalPer100k);
        Assert.Equal(1_066_710, model.Demand!.Population);
        Assert.Equal(12.4m, model.Demand.Percent65Plus);
    }

    [Fact]
    public async Task Brief_AMetroAreaIsTheSumOfItsCounties_AndHasPay()
    {
        Supply("13121", NursePractitioner, 12);
        Supply("48453", NursePractitioner, 3);

        var model = await Service().Get(await Slug(NursePractitioner), Area(cbsa: "12060"));

        Assert.Equal("Metro", model.Area.Level);
        Assert.Equal("Atlanta-Sandy Springs-Roswell, GA", model.Area.Name);
        Assert.Equal(12, model.Supply!.ProviderCount);
        Assert.Null(model.Supply.StatePer100k);
        Assert.Equal(122_180, model.Pay!.AnnualMedian);
        Assert.Equal("29-1171", model.Pay.SocCode);
        Assert.Equal(2024, model.Pay.Year);
        Assert.Equal("PrimaryCare", model.Demand!.DesignationDiscipline);
        Assert.Equal(1, model.Demand.HpsaCounties);
        Assert.Equal(1, model.Demand.MuaCounties);
        Assert.Equal(2, model.Demand.HealthCenterSites);
    }

    [Fact]
    public async Task Brief_ACounty_HasItsOwnFigures_AndNoPayOutsideAMetro()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("17031", NursePractitioner, 4);

        var fulton = await Service().Get(await Slug(FamilyMedicine), Area(county: "13121"));
        var cook = await Service().Get(await Slug(NursePractitioner), Area(county: "17031"));

        Assert.Equal("County", fulton.Area.Level);
        Assert.Equal("Fulton County, Georgia", fulton.Area.Name);
        Assert.Equal("GA", fulton.Area.State);
        Assert.Equal(1, fulton.Area.CountyCount);
        Assert.Equal(10, fulton.Supply!.ProviderCount);
        Assert.False(fulton.Demand!.MedianHouseholdIncomeIsAverage);
        Assert.Equal(87_000, fulton.Demand.MedianHouseholdIncome);
        // wages exist for Fulton's metro, but BLS suppressed the family medicine figures
        Assert.Null(fulton.Pay);
        Assert.Null(cook.Pay);
        Assert.Equal(0, cook.Demand!.HpsaCounties);
    }

    [Fact]
    public async Task Brief_AnAreaWithNoSupply_IsZeroNotMissing()
    {
        Supply("13121", FamilyMedicine, 10, known: 4, years40Plus: 1);

        var model = await Service().Get(await Slug(FamilyMedicine), Area(county: "17031"));

        Assert.Equal(0, model.Supply!.ProviderCount);
        Assert.Equal(0m, model.Supply.Per100k);
        Assert.Equal(0, model.Supply.CountiesWithSupply);
        Assert.Null(model.Age!.RetirementExposure);
        Assert.Null(model.Age.KnownShare);
        Assert.Equal(0, model.Pipeline!.NewNpiLast12Months);
        Assert.Null(model.Billing);
    }

    [Fact]
    public async Task Brief_AnAreaWithNoPopulation_HasACountButNoRate()
    {
        Supply("48201", FamilyMedicine, 6);

        var model = await Service().Get(await Slug(FamilyMedicine), Area(county: "48201"));

        Assert.Equal(6, model.Supply!.ProviderCount);
        Assert.Null(model.Supply.Population);
        Assert.Null(model.Supply.Per100k);
        Assert.Equal(0, model.Supply.CountiesWithPopulation);
        Assert.Null(model.Demand);
    }

    [Fact]
    public async Task Brief_BillingOrganizations_AreTheLeaderboardRankingForTheSameInputs()
    {
        Supply("13121", FamilyMedicine, 10);
        var slug = await Slug(FamilyMedicine);

        var brief = await Service().Get(slug, Area(county: "13121"));
        var employers = await Service().Get(slug, new MarketEmployersQueryModel { County = "13121" });
        var board = await GetService<OrganizationService>(GetService<TaxonomyService>(), ProviderService())
            .Get(new OrganizationLeaderboardQueryModel { TaxonomyCode = FamilyMedicine, CountyFips = "13121" });

        Assert.Equal(MockNpis.GeneralHospital, brief.Billing!.Organizations[0].Npi);
        Assert.Equal(1, brief.Billing.Organizations[0].ClinicianCount);
        Assert.Equal(board.Items.Select(x => (x.Npi, x.ClinicianCount)), employers.Items.Select(x => (x.Npi, x.ClinicianCount)));
        Assert.Equal(employers.Items.Select(x => x.Npi), brief.Billing.Organizations.Select(x => x.Npi));
        Assert.False(string.IsNullOrWhiteSpace(brief.Billing.Source));
    }

    [Fact]
    public async Task Employers_FilterByAreaAndTaxonomy()
    {
        var slug = await Slug(FamilyMedicine);

        var national = await Service().Get(slug, new MarketEmployersQueryModel());
        var texas = await Service().Get(slug, new MarketEmployersQueryModel { State = "TX" });
        var atlanta = await Service().Get(slug, new MarketEmployersQueryModel { Cbsa = "12060" });
        var austin = await Service().Get(slug, new MarketEmployersQueryModel { Cbsa = "12420" });
        var nurses = await Service().Get(await Slug(NursePractitioner), new MarketEmployersQueryModel());

        Assert.Single(national.Items);
        Assert.Empty(texas.Items);
        Assert.Single(atlanta.Items);
        Assert.Empty(austin.Items);
        Assert.Empty(nurses.Items);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(slug, new MarketEmployersQueryModel { Cbsa = "99999" }));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(slug, new MarketEmployersQueryModel { State = "GA", County = "13121" }));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(slug, new MarketEmployersQueryModel { PageSize = 51 }));
    }

    [Fact]
    public async Task Brief_Medicare_SumsTheAreasClinicians()
    {
        Supply("13121", FamilyMedicine, 10);
        var slug = await Slug(FamilyMedicine);

        var georgia = await Service().Get(slug, Area(state: "GA"));
        var texas = await Service().Get(slug, Area(state: "TX"));

        Assert.Equal(2023, georgia.Medicare!.DataYear);
        Assert.Equal(1, georgia.Medicare.ProviderCount);
        Assert.Equal(1980, georgia.Medicare.Services);
        Assert.Equal(412, georgia.Medicare.Beneficiaries);
        Assert.Null(texas.Medicare);
    }

    [Fact]
    public async Task Specialties_ListTheFieldsWithSupply_ByName()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("48453", FamilyMedicine, 7);
        Supply("13121", NursePractitioner, 3);
        Supply("13121", "225100000X", 0);

        var list = await Service().GetSpecialties();

        Assert.Equal(2, list.Items.Count);
        Assert.Equal(17, list.Items.Single(x => x.Slug == "family-medicine").ProviderCount);
        Assert.Equal(list.Items.OrderBy(x => x.Name, StringComparer.Ordinal).Select(x => x.Slug), list.Items.Select(x => x.Slug));
    }

    private static MarketMetricQueryModel Metric(MarketMetricConstants metric, string? slug = null, string? group = null) => new() { Metric = metric, Slug = slug, Group = group };

    private async Task<long> People() => await context.AreaDemographics.Where(x => x.Population > 0).SumAsync(x => (long)x.Population!.Value);

    [Fact]
    public async Task Metric_SupplyPer100k_RatesPopulatedCountiesAndLeavesTheRestUncolored()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("48453", FamilyMedicine, 5);
        Supply("13089", FamilyMedicine, 5);
        context.AreaDemographics.Add(new DbEntity.AreaDemographics { GeographyType = AreaGeographyConstants.County, GeographyCode = "13999", SurveyYear = 2023, AreaName = "Tiny", Population = MarketService.MetricPopulationFloor - 1 });
        context.SaveChanges();
        context.ChangeTracker.Clear();
        Supply("13999", FamilyMedicine, 3);

        var model = await Service().Get(Metric(MarketMetricConstants.SupplyPer100k, slug: await Slug(FamilyMedicine)));

        Assert.Equal("Family Medicine", model.Name);
        Assert.Equal(MarketService.MetricPopulationFloor, model.PopulationFloor);
        Assert.Equal(Math.Round(10 * 100000m / 1_066_710, 2), model.Counties.Single(x => x.CountyFips == "13121").Value);
        Assert.Equal(Math.Round(5 * 100000m / 1_290_188, 2), model.Counties.Single(x => x.CountyFips == "48453").Value);
        Assert.Equal(0m, model.Counties.Single(x => x.CountyFips == "17031").Value);
        var noPopulation = model.Counties.Single(x => x.CountyFips == "13089");
        Assert.Null(noPopulation.Value);
        Assert.Equal(5, noPopulation.ProviderCount);
        var tiny = model.Counties.Single(x => x.CountyFips == "13999");
        Assert.Null(tiny.Value);
        Assert.Equal(3, tiny.ProviderCount);
        Assert.NotNull(model.AsOf);
        Assert.Equal(model.Counties.Select(x => x.CountyFips).Order(StringComparer.Ordinal), model.Counties.Select(x => x.CountyFips));
    }

    [Fact]
    public async Task Metric_SupplyGap_IsTheCountyRateAsAPercentOfTheNationalRate()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("48453", FamilyMedicine, 5);

        var model = await Service().Get(Metric(MarketMetricConstants.SupplyGap, slug: await Slug(FamilyMedicine)));

        var people = await People();
        var national = Math.Round(15 * 100000m / people, 2);
        Assert.Equal(national, model.NationalPer100k);
        var fulton = 10 * 100000m / 1_066_710;
        Assert.Equal(Math.Round(fulton / national * 100m, 1), model.Counties.Single(x => x.CountyFips == "13121").Value);
        Assert.Equal(0m, model.Counties.Single(x => x.CountyFips == "17031").Value);
    }

    [Fact]
    public async Task Metric_NewNpiPer100k_UsesTheLastYear()
    {
        Supply("13121", FamilyMedicine, 10, new365: 4, new90: 1);

        var model = await Service().Get(Metric(MarketMetricConstants.NewNpiPer100k, slug: await Slug(FamilyMedicine)));

        Assert.Equal(Math.Round(4 * 100000m / 1_066_710, 2), model.Counties.Single(x => x.CountyFips == "13121").Value);
    }

    [Fact]
    public async Task Metric_RetirementExposure_NeedsFiveClinicians()
    {
        Supply("13121", FamilyMedicine, 10, known: 8, years30To39: 2, years40Plus: 2);
        Supply("48453", FamilyMedicine, 4, known: 4, years40Plus: 4);

        var model = await Service().Get(Metric(MarketMetricConstants.RetirementExposure, slug: await Slug(FamilyMedicine)));

        Assert.Equal(0.5m, model.Counties.Single(x => x.CountyFips == "13121").Value);
        Assert.Null(model.Counties.Single(x => x.CountyFips == "48453").Value);
        Assert.Equal(4, model.Counties.Single(x => x.CountyFips == "48453").ProviderCount);
    }

    [Fact]
    public async Task Metric_Group_SumsTheGroupsSpecialtiesOnly()
    {
        Supply("13121", FamilyMedicine, 10);
        Supply("13121", "208000000X", 6);
        Supply("13121", NursePractitioner, 99);

        var model = await Service().Get(Metric(MarketMetricConstants.SupplyPer100k, group: "primary care"));

        Assert.Equal(TaxonomyGroups.PrimaryCare, model.Group);
        Assert.Null(model.Slug);
        Assert.Equal(16, model.Counties.Single(x => x.CountyFips == "13121").ProviderCount);
    }

    [Fact]
    public async Task Metric_BadRequests_AreRejected()
    {
        var slug = await Slug(FamilyMedicine);

        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(Metric(MarketMetricConstants.Unknown, slug: slug)));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(Metric(MarketMetricConstants.SupplyGap)));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(Metric(MarketMetricConstants.SupplyGap, slug: slug, group: TaxonomyGroups.PrimaryCare)));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(Metric(MarketMetricConstants.SupplyGap, slug: "underwater-basket-weaving")));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get(Metric(MarketMetricConstants.SupplyGap, group: "Not a field")));
    }

    [Fact]
    public async Task Metric_NoComputedSupply_HasNoCounties()
    {
        var model = await Service().Get(Metric(MarketMetricConstants.SupplyPer100k, slug: await Slug(FamilyMedicine)));

        Assert.Empty(model.Counties);
        Assert.Null(model.AsOf);
    }

    [Fact]
    public async Task Metric_LocumReadyShare_IsOffUnlessTheRecruiterSignalsAreOn()
    {
        Supply("13121", FamilyMedicine, 10);
        var jane = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        context.ProviderSignal.Add(new DbEntity.ProviderSignal { ProviderId = jane, LicenseStateCount = MarketService.LocumReadyMinStates, ComputedTimestamp = Computed });
        context.SaveChanges();
        context.ChangeTracker.Clear();
        var slug = await Slug(FamilyMedicine);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service(signals: false).Get(Metric(MarketMetricConstants.LocumReadyShare, slug: slug)));

        var model = await Service(signals: true).Get(Metric(MarketMetricConstants.LocumReadyShare, slug: slug));
        Assert.Equal(0.1m, model.Counties.Single(x => x.CountyFips == "13121").Value);
    }
}
