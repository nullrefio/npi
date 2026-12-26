using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>Area data (plan W7): the county as a place, the county supply for the map, and the area context of a provider.</summary>
public class AreaServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private AreaService Service() => GetService<AreaService>();

    private int ActiveIndividualsIn(string zip, string group)
    {
        var groupByCode = context.Taxonomy.AsEnumerable().ToDictionary(x => x.Code, x => TaxonomyGroups.Find(x.Classification, x.Specialization));
        return context.Provider
            .Where(p => p.EntityType == NpiEntityTypeConstants.Individual && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate) && p.PracticePostalCode5 == zip)
            .Select(p => p.ProviderTaxonomyList.Where(t => t.IsPrimary).Select(t => t.TaxonomyCode).FirstOrDefault())
            .AsEnumerable()
            .Count(code => code != null && groupByCode.GetValueOrDefault(code) == group);
    }

    [Fact]
    public async Task County_ReturnsPopulation_MetroArea_Supply_AndMetroWages()
    {
        var county = await Service().Get("13121");

        Assert.Equal("Fulton County", county.CountyName);
        Assert.Equal(2023, county.Demographics!.SurveyYear);
        Assert.Equal(1_066_710, county.Demographics.Population);
        Assert.Equal(12.4m, county.Demographics.Percent65Plus);
        Assert.Equal(87_000, county.Demographics.MedianHouseholdIncome);
        Assert.Equal("12060", county.Cbsa!.CbsaCode);
        Assert.Equal(CbsaMetroTypeConstants.Metro, county.Cbsa.MetroType);

        var primary = county.Supply.Single(x => x.TaxonomyGroup == TaxonomyGroups.PrimaryCare);
        Assert.Equal(ActiveIndividualsIn("30342", TaxonomyGroups.PrimaryCare) + ActiveIndividualsIn("30303", TaxonomyGroups.PrimaryCare), primary.ProviderCount);
        Assert.Equal(Math.Round(primary.ProviderCount * 100000m / 1_066_710m, 2), primary.Per100k);

        // Georgia has only this county's population loaded, so the state figure equals the county's
        Assert.Equal(primary.Per100k, primary.StatePer100k);

        // wages are the metro's, in SOC order; a figure BLS hid stays null
        Assert.Equal(["29-1123", "29-1171", "29-1215"], county.Wages.Select(x => x.SocCode).ToList());
        Assert.Equal(122_180m, county.Wages.Single(x => x.SocCode == "29-1171").AnnualMedian);
        Assert.Null(county.Wages.Single(x => x.SocCode == "29-1215").AnnualMedian);
        Assert.All(county.Wages, x => Assert.Equal(2024, x.Year));
    }

    [Fact]
    public async Task County_SupplyIsInGroupOrder()
    {
        var county = await Service().Get("13121");
        var order = county.Supply.Select(x => TaxonomyGroups.All.ToList().IndexOf(x.TaxonomyGroup)).ToList();
        Assert.Equal(order.OrderBy(x => x).ToList(), order);
    }

    [Fact]
    public async Task County_WithoutAMetroArea_HasNoWages()
    {
        var chicago = await Service().Get("17031");
        Assert.Null(chicago.Cbsa);
        Assert.Empty(chicago.Wages);
        Assert.Equal(5_275_541, chicago.Demographics!.Population);
    }

    [Fact]
    public async Task County_MetroWithoutWages_HasNone_AndAnUnknownCountyIsNotAnError()
    {
        Assert.Empty((await Service().Get("48453")).Wages);

        var unknown = await Service().Get("99999");
        Assert.Equal("99999", unknown.CountyFips);
        Assert.Null(unknown.CountyName);
        Assert.Null(unknown.Demographics);
        Assert.Null(unknown.Cbsa);
        Assert.Empty(unknown.Supply);
        Assert.Empty(unknown.Wages);
    }

    [Fact]
    public async Task County_CountyWithProvidersButNoPopulation_HasTheCountAndNoRate()
    {
        var harris = await Service().Get("48201");
        Assert.Null(harris.Demographics);
        Assert.NotEmpty(harris.Supply);
        Assert.All(harris.Supply, x => Assert.Null(x.Per100k));
    }

    [Fact]
    public async Task County_StateFigureCountsOnlyCountiesWithAPopulation()
    {
        // Texas: Travis has a population, Harris and Dallas do not. The state rate divides Travis's providers by Travis's population alone.
        var travis = await Service().Get("48453");
        foreach (var line in travis.Supply)
        {
            Assert.Equal(line.Per100k, line.StatePer100k);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("123456")]
    [InlineData("13a21")]
    public async Task County_RejectsAMalformedFipsCode(string fips) =>
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().Get(fips));

    [Fact]
    public async Task CountySupply_ListsEveryCountyForTheField_OrderedByFips()
    {
        var items = (await Service().GetCountySupply("Primary care")).Items;

        Assert.Equal(items.OrderBy(x => x.CountyFips, StringComparer.Ordinal).Select(x => x.CountyFips), items.Select(x => x.CountyFips));
        Assert.Contains(items, x => x.CountyFips == "13121" && x.ProviderCount > 0 && x.Per100k > 0);
        // a county with providers but no population has the count and a null rate
        Assert.All(items.Where(x => x.CountyFips == "48201"), x => Assert.Null(x.Per100k));
    }

    [Fact]
    public async Task CountySupply_ACountyWithPeopleButNoProviders_CountsAsZero()
    {
        var rows = context.AreaProviderSupply.Where(x => x.CountyFips == "13121" && x.TaxonomyGroup == TaxonomyGroups.PrimaryCare);
        context.AreaProviderSupply.RemoveRange(rows);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var item = (await Service().GetCountySupply("Primary care")).Items.Single(x => x.CountyFips == "13121");
        Assert.Equal(0, item.ProviderCount);
        Assert.Equal(0m, item.Per100k);
    }

    [Fact]
    public async Task CountySupply_BeforeTheSupplyIsComputed_IsEmpty()
    {
        context.AreaProviderSupply.RemoveRange(context.AreaProviderSupply);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Empty((await Service().GetCountySupply("Primary care")).Items);
    }

    [Fact]
    public async Task CountySupply_AnUnknownFieldIsRejected_AndTheNameIsMatchedWithoutCase()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().GetCountySupply("Cardiology"));
        await Assert.ThrowsAsync<RequestValidationException>(() => Service().GetCountySupply(""));
        Assert.NotEmpty((await Service().GetCountySupply("PRIMARY CARE")).Items);
    }

    [Fact]
    public async Task SupplyGroups_AreTheCheckedInGroups()
    {
        var groups = (await Service().GetSupplyGroups()).Items;
        Assert.Equal(TaxonomyGroups.All, groups.Select(x => x.Name).ToList());
    }

    [Fact]
    public async Task ProviderContext_FamilyMedicineInFulton_HasPopulationSupplyAndNoWageWhenBlsHidIt()
    {
        var provider = await ProviderService().Get(MockNpis.SmithJane);
        var area = provider.AreaContext!;

        Assert.Equal("13121", area.CountyFips);
        Assert.Equal("Fulton County", area.CountyName);
        Assert.Equal(1_066_710, area.Population);
        Assert.Equal(2023, area.PopulationYear);
        Assert.Equal(TaxonomyGroups.PrimaryCare, area.SupplyGroup);
        Assert.True(area.SupplyCount > 0);
        Assert.Equal(Math.Round(area.SupplyCount!.Value * 100000m / 1_066_710m, 2), area.SupplyPer100k);
        Assert.Equal(area.SupplyPer100k, area.StateSupplyPer100k);
        // BLS hid the family medicine physician figures: no wage line, not a zero
        Assert.Null(area.Wage);
    }

    [Fact]
    public async Task ProviderContext_PhysicalTherapistAndNursePractitioner_GetTheirOccupationsWage()
    {
        // the fixture's PT is in Seattle (no county), so the wage comes from a PT row moved to an Atlanta ZIP
        var pt = await context.Provider.Include(x => x.ProviderTaxonomyList).SingleAsync(x => x.Npi == MockNpis.TaylorAlex);
        pt.PracticePostalCode5 = "30303";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var area = (await ProviderService().Get(MockNpis.TaylorAlex)).AreaContext!;
        Assert.Equal("Physical Therapists", area.Wage!.OccupationTitle);
        Assert.Equal(91_950m, area.Wage.AnnualMedian);
        Assert.Equal("Atlanta-Sandy Springs-Roswell, GA", area.Wage.AreaName);
        Assert.Equal(TaxonomyGroups.RehabilitationTherapy, area.SupplyGroup);
    }

    [Fact]
    public async Task ProviderContext_TaxonomyInNoGroup_HasThePlaceButNoSupplyLine()
    {
        // the cardiologist: Internal Medicine / Cardiovascular Disease is not a supply group
        var area = (await ProviderService().Get(MockNpis.SmithJohn)).AreaContext!;
        Assert.Equal("13121", area.CountyFips);
        Assert.Equal(1_066_710, area.Population);
        Assert.Null(area.SupplyGroup);
        Assert.Null(area.SupplyCount);
        Assert.Null(area.SupplyPer100k);
    }

    [Fact]
    public async Task ProviderContext_ZipWithoutACounty_IsNull()
    {
        Assert.Null((await ProviderService().Get(MockNpis.LeeSam)).AreaContext);
    }

    [Fact]
    public async Task ProviderContext_SupplyNotComputedYet_SaysNothingAboutTheCount()
    {
        context.AreaProviderSupply.RemoveRange(context.AreaProviderSupply);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var area = (await ProviderService().Get(MockNpis.SmithJane)).AreaContext!;
        Assert.Equal(TaxonomyGroups.PrimaryCare, area.SupplyGroup);
        Assert.Null(area.SupplyCount);
        Assert.Null(area.SupplyPer100k);
        Assert.Equal(1_066_710, area.Population);
    }

    [Fact]
    public async Task ProviderContext_BatchGetsEachProvidersOwnContext()
    {
        var items = (await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.JonesMaria, MockNpis.LeeSam] })).Items;

        Assert.Equal("13121", items.Single(x => x.Npi == MockNpis.SmithJane).AreaContext!.CountyFips);
        Assert.Equal("48453", items.Single(x => x.Npi == MockNpis.JonesMaria).AreaContext!.CountyFips);
        Assert.Equal(TaxonomyGroups.NursePractitioners, items.Single(x => x.Npi == MockNpis.JonesMaria).AreaContext!.SupplyGroup);
        Assert.Null(items.Single(x => x.Npi == MockNpis.LeeSam).AreaContext);
    }

    [Fact]
    public async Task ProviderContext_CountsVaFacilitiesWithin25Miles()
    {
        // Atlanta VA center is about 5 miles from 30342; Dallas is far away
        Assert.Equal(1, (await ProviderService().Get(MockNpis.SmithJane)).AreaContext!.VaFacilitiesWithin25Miles);
        // Texas providers (Austin) have none nearby: a known zero, not a missing figure
        Assert.Equal(0, (await ProviderService().Get(MockNpis.JonesMaria)).AreaContext!.VaFacilitiesWithin25Miles);
    }

    [Fact]
    public async Task ProviderContext_NoVaDataLoaded_LeavesTheCountNull()
    {
        context.VaFacility.RemoveRange(context.VaFacility);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Null((await ProviderService().Get(MockNpis.SmithJane)).AreaContext!.VaFacilitiesWithin25Miles);
    }

    [Fact]
    public async Task ProviderContext_ZipWithoutACentre_LeavesTheVaCountNull()
    {
        var zip = context.ZipGeo.Single(x => x.Zip5 == "30342");
        zip.Latitude = null;
        zip.Longitude = null;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Null((await ProviderService().Get(MockNpis.SmithJane)).AreaContext!.VaFacilitiesWithin25Miles);
    }
}
