using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Medicare fee schedule (plan W6): one code across localities, the county amounts for the map, and the rate where a provider practices.</summary>
public class FeeScheduleServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private FeeScheduleService Service() => GetService<FeeScheduleService>();

    [Fact]
    public async Task Code_ListsEveryLocality_WithThePreviousYearBeside()
    {
        var model = await Service().Get("99213", null);

        Assert.Equal(2026, model.Year);
        Assert.Equal(2025, model.PreviousYear);
        Assert.Equal([2026, 2025], model.Years);
        Assert.Equal(["ATLANTA", "CHICAGO", "REST OF TEXAS"], model.Localities.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToList());
        // state then name order: GA, IL, TX
        Assert.Equal(["GA", "IL", "TX"], model.Localities.Select(x => x.State).ToList());

        var atlanta = model.Localities.Single(x => x.Name == "ATLANTA");
        Assert.Equal(90.00m, atlanta.NonFacilityAmount);
        Assert.Equal(55.00m, atlanta.FacilityAmount);
        Assert.Equal(88.00m, atlanta.PreviousNonFacilityAmount);
        Assert.Equal(54.00m, atlanta.PreviousFacilityAmount);
        Assert.Equal(1, atlanta.CountyCount);
    }

    [Fact]
    public async Task Code_TakesTheDescriptionFromTheUtilizationData()
    {
        Assert.Equal("Established patient office or other outpatient visit, 20-29 minutes", (await Service().Get("99213", null)).Description);
        // priced, but no provider in the fixture bills it
        Assert.Null((await Service().Get("71046", null)).Description);
    }

    [Fact]
    public async Task Code_IsMatchedWithoutCase_AndOnlyTheGlobalRowCounts()
    {
        var model = await Service().Get("71046", null);

        var atlanta = Assert.Single(model.Localities);
        Assert.Equal("71046", model.HcpcsCode);
        Assert.Equal(40.00m, atlanta.NonFacilityAmount);
        Assert.Null(atlanta.FacilityAmount);
        Assert.Equal("99213", (await Service().Get(" 99213 ", null)).HcpcsCode);
    }

    [Fact]
    public async Task Code_PricedInOneYearOnly_HasNoPreviousYear_AndAnEarlierYearCanBeAsked()
    {
        var model = await Service().Get("27447", null);
        Assert.Null(model.PreviousYear);
        Assert.All(model.Localities, x => Assert.Null(x.NonFacilityAmount));
        Assert.All(model.Localities, x => Assert.Null(x.PreviousFacilityAmount));

        var older = await Service().Get("99214", 2025);
        Assert.Equal(2025, older.Year);
        Assert.Null(older.PreviousYear);
        Assert.Equal(128.00m, older.Localities.Single(x => x.State == "GA").NonFacilityAmount);
    }

    [Fact]
    public async Task Code_AnUnpricedCodeOrYear_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("G0439", null));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("27447", 2025));
    }

    [Theory]
    [InlineData("")]
    [InlineData("9921")]
    [InlineData("992134")]
    [InlineData("9921-")]
    public async Task Code_RejectsAMalformedCode(string code) =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(code, null));

    [Fact]
    public async Task CountyAmounts_GivesEachCountyItsLocalitysAmount_OrderedByFips()
    {
        var items = (await Service().GetCountyAmounts("99214", null)).Items;

        // Cook's locality has no 99214 rate, so Cook is absent rather than zero
        Assert.Equal(["13121", "48453"], items.Select(x => x.CountyFips).ToList());
        Assert.Equal(("10212", "01"), (items[0].CarrierNumber, items[0].LocalityCode));
        Assert.Equal(130.00m, items[0].NonFacilityAmount);
        Assert.Equal(86.00m, items[1].FacilityAmount);
    }

    [Fact]
    public async Task CountyAmounts_CanAskAnEarlierYear()
    {
        var items = (await Service().GetCountyAmounts("99213", 2025)).Items;
        Assert.Equal(88.00m, items.Single(x => x.CountyFips == "13121").NonFacilityAmount);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetCountyAmounts("99213", 2024));
    }

    [Fact]
    public async Task ProviderRates_UsesTheLocalityOfThePracticeZip()
    {
        var rates = await Service().GetProviderRates([
            new ProviderRateInput("30342", ["99213", "99214", "G0439"]),
            new ProviderRateInput("78701", ["99213"]),
            new ProviderRateInput(null, ["99213"]),
            new ProviderRateInput("99999", ["99213"]),
            new ProviderRateInput("30342", []),
        ]);

        Assert.Equal(["99213", "99214"], rates[0].Keys.OrderBy(x => x, StringComparer.Ordinal).ToList());
        Assert.Equal("ATLANTA", rates[0]["99213"].LocalityName);
        Assert.Equal(2026, rates[0]["99213"].Year);
        Assert.Equal(90.00m, rates[0]["99213"].NonFacilityAmount);
        Assert.Equal(85.00m, rates[1]["99213"].NonFacilityAmount);
        Assert.Empty(rates[2]);
        Assert.Empty(rates[3]);
        Assert.Empty(rates[4]);
    }

    [Fact]
    public async Task ProviderRates_BeforeTheScheduleIsLoaded_AreEmpty()
    {
        context.FeeScheduleRate.RemoveRange(context.FeeScheduleRate);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var rates = await Service().GetProviderRates([new ProviderRateInput("30342", ["99213"])]);
        Assert.Empty(rates[0]);
    }

    [Fact]
    public async Task Provider_TopServicesCarryTheMedicareRateOfThePracticeLocality()
    {
        var top = (await ProviderService().Get(MockNpis.SmithJane)).PracticeActivity!.TopServices;

        var visit = top.Single(x => x.HcpcsCode == "99213").MedicareRate!;
        Assert.Equal("ATLANTA", visit.LocalityName);
        Assert.Equal(90.00m, visit.NonFacilityAmount);
        Assert.Equal(55.00m, visit.FacilityAmount);
        // G0439 is not priced by the schedule: no rate, not zero
        Assert.Null(top.Single(x => x.HcpcsCode == "G0439").MedicareRate);
    }

    [Fact]
    public async Task Provider_ZipWithoutACounty_HasNoRates()
    {
        var provider = await ProviderService().Get(MockNpis.LeeSam);
        Assert.All(provider.PracticeActivity?.TopServices ?? [], x => Assert.Null(x.MedicareRate));
    }
}
