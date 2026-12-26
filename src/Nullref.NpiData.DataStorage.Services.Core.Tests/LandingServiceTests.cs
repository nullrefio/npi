using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The search-engine landing pages (plan W9) over the fixed fixture rows of <c>SeedLanding</c>.</summary>
public class LandingServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private LandingService Service() => GetService<LandingService>();

    [Fact]
    public async Task Specialties_ListsEverySpecialtyWithProviders_WithTheNationalCount_ByName()
    {
        var items = (await Service().GetSpecialties()).Items;

        Assert.Equal(["Cardiovascular Disease (Internal Medicine)", "Family (Nurse Practitioner)", "Family Medicine"], items.Select(x => x.Name).ToList());
        var family = items.Single(x => x.Slug == "family-medicine");
        Assert.Equal(900 + 700 + 3 + 25, family.ProviderCount);
        Assert.Equal("internal-medicine-cardiovascular-disease", items[0].Slug);
    }

    [Fact]
    public async Task States_ListsTheStateTotals_ByName()
    {
        var items = (await Service().GetStates()).Items;
        Assert.Equal(["Georgia", "Illinois", "Missouri", "Texas"], items.Select(x => x.StateName).ToList());
        Assert.Equal(4000, items.Single(x => x.State == "GA").ProviderCount);
    }

    [Fact]
    public async Task Specialty_HasTheNationalCount_TheTopStates_AndIsIndexable()
    {
        var page = await Service().GetSpecialty("family-medicine");

        Assert.Equal("207Q00000X", page.Specialty.TaxonomyCode);
        Assert.Equal("Family Medicine", page.Specialty.Name);
        Assert.Equal(1628, page.ProviderCount);
        Assert.Equal(["GA", "TX", "MO", "IL"], page.TopStates.Select(x => x.State).ToList());
        Assert.Equal("Georgia", page.TopStates[0].StateName);
        Assert.True(page.IsIndexable);
    }

    [Fact]
    public async Task Specialty_BelowTheThreshold_IsShownButNotIndexable()
    {
        var page = await Service().GetSpecialty("nurse-practitioner-family");
        Assert.Equal(4, page.ProviderCount);
        Assert.False(page.IsIndexable);
    }

    [Fact]
    public async Task Specialty_ASlugIsMatchedWithoutCase_AndAnUnknownOneIsNotFound()
    {
        Assert.Equal("207Q00000X", (await Service().GetSpecialty("Family-Medicine")).Specialty.TaxonomyCode);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialty("underwater-basket-weaving"));
        // a taxonomy that exists but has no providers is not a landing page either
        Assert.Equal(0, (await Service().GetSpecialty("pediatrics")).ProviderCount);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialty(""));
    }

    [Fact]
    public async Task SpecialtyState_HasTheCount_TheTopCitiesAboveTheThreshold_AndTheFieldsRate()
    {
        var page = await Service().GetSpecialtyState("family-medicine", "ga");

        Assert.Equal("GA", page.State);
        Assert.Equal("Georgia", page.StateName);
        Assert.Equal(900, page.ProviderCount);
        Assert.Equal([("atlanta", 300), ("decatur", 40)], page.TopCities.Select(x => (x.CitySlug, x.ProviderCount)).ToList());
        Assert.Equal("ATLANTA", page.TopCities[0].CityName);
        Assert.True(page.IsIndexable);

        // Family Medicine is in the primary care supply group; the fixture has Fulton County's population only for Georgia
        var supply = page.Supply!;
        Assert.Equal(TaxonomyGroups.PrimaryCare, supply.TaxonomyGroup);
        var fulton = context.AreaProviderSupply.Single(x => x.CountyFips == "13121" && x.TaxonomyGroup == TaxonomyGroups.PrimaryCare).ProviderCount;
        Assert.Equal(Math.Round(fulton * 100000m / 1_066_710m, 2), supply.StatePer100k);
        Assert.NotNull(supply.NationalPer100k);
    }

    [Fact]
    public async Task SpecialtyState_ASpecialtyInNoSupplyGroup_HasNoRate_AndAThinStateIsNotIndexable()
    {
        Assert.Null((await Service().GetSpecialtyState("internal-medicine-cardiovascular-disease", "GA")).Supply);

        var illinois = await Service().GetSpecialtyState("family-medicine", "IL");
        Assert.Equal(3, illinois.ProviderCount);
        Assert.False(illinois.IsIndexable);
        Assert.Empty(illinois.TopCities);
    }

    [Fact]
    public async Task SpecialtyState_NoProvidersThereOrAnUnknownState_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialtyState("internal-medicine-cardiovascular-disease", "IL"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialtyState("family-medicine", "ZZ"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialtyState("nope", "GA"));
    }

    [Fact]
    public async Task SpecialtyCity_HasTheCount_TheCityAndTheCounty()
    {
        var page = await Service().GetSpecialtyCity("family-medicine", "GA", "atlanta");

        Assert.Equal(300, page.ProviderCount);
        Assert.True(page.IsIndexable);
        Assert.Equal("ATLANTA", page.City.CityName);
        Assert.Equal("13121", page.City.CountyFips);
        Assert.Equal("Fulton County", page.City.CountyName);
        Assert.False(page.City.SplitByCounty);
        Assert.Equal(1200, page.City.ProviderCount);
    }

    [Fact]
    public async Task SpecialtyCity_FewerThanFiveProviders_HasNoCount_AndIsNotIndexable()
    {
        var page = await Service().GetSpecialtyCity("internal-medicine-cardiovascular-disease", "TX", "austin");
        Assert.Null(page.ProviderCount);
        Assert.False(page.IsIndexable);
        Assert.Equal("AUSTIN", page.City.CityName);
    }

    [Fact]
    public async Task SpecialtyCity_ASplitCityCarriesItsCounty()
    {
        var page = await Service().GetSpecialtyCity("family-medicine", "MO", "springfield-greene-county");
        Assert.True(page.City.SplitByCounty);
        Assert.Equal("29077", page.City.CountyFips);
        Assert.Equal(20, page.ProviderCount);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialtyCity("family-medicine", "MO", "springfield"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetSpecialtyCity("family-medicine", "GA", "houston"));
    }

    [Fact]
    public async Task LocationState_HasTheTotal_TheTopCitiesAndTheTopSpecialties()
    {
        var page = await Service().GetLocationState("TX");

        Assert.Equal(3500, page.ProviderCount);
        Assert.Equal(["houston", "austin"], page.TopCities.Select(x => x.CitySlug).ToList());
        Assert.Equal(["family-medicine", "internal-medicine-cardiovascular-disease", "nurse-practitioner-family"], page.TopSpecialties.Select(x => x.Slug).ToList());
        Assert.True(page.IsIndexable);
        Assert.False((await Service().GetLocationState("IL")).IsIndexable);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetLocationState("WA"));
    }

    [Fact]
    public async Task LocationCity_ListsTheSpecialtiesOfTheCity()
    {
        var page = await Service().GetLocationCity("GA", "atlanta");
        Assert.Equal("ATLANTA", page.City.CityName);
        Assert.Equal(["family-medicine", "internal-medicine-cardiovascular-disease"], page.Specialties.Select(x => x.Slug).ToList());
        Assert.Equal([300, 60], page.Specialties.Select(x => x.ProviderCount).ToList());
        Assert.True(page.IsIndexable);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetLocationCity("GA", "nowhere"));
    }

    [Fact]
    public async Task Slugs_OfTheFixtureTaxonomies_AreUnique()
    {
        var taxonomies = await Service().Taxonomies();
        Assert.Equal(taxonomies.ByCode.Count, taxonomies.BySlug.Count);
    }
}
