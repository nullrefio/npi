using System.Net;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class LandingControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{LandingController.ControllerMainPath}";

    private record Item(string Slug, string Name, int ProviderCount);
    private record ListDto(List<Item> Items);
    private record SpecialtyPage(int ProviderCount, bool IsIndexable);
    private record CityDto(string CitySlug, string CityName, string? CountyFips, bool SplitByCounty);
    private record SpecialtyCityPage(CityDto City, int? ProviderCount, bool IsIndexable);
    private record StatePage(string StateName, int ProviderCount, bool IsIndexable);

    [Fact]
    public async Task Specialties_AreListed_Anonymously()
    {
        var list = await ReadOk<ListDto>(await _client.GetAsync($"{DomainPath}/specialty"));
        Assert.Contains(list.Items, x => x.Slug == "family-medicine");
    }

    [Fact]
    public async Task Specialty_StateAndCity_ReturnPages()
    {
        var national = await ReadOk<SpecialtyPage>(await _client.GetAsync($"{DomainPath}/specialty/family-medicine"));
        Assert.True(national.IsIndexable);
        var state = await ReadOk<StatePage>(await _client.GetAsync($"{DomainPath}/specialty/family-medicine/ga"));
        Assert.Equal("Georgia", state.StateName);
        var city = await ReadOk<SpecialtyCityPage>(await _client.GetAsync($"{DomainPath}/specialty/family-medicine/ga/atlanta"));
        Assert.Equal("ATLANTA", city.City.CityName); // as published by NPPES; the website title-cases it
    }

    [Fact]
    public async Task Location_StateAndCity_ReturnPages()
    {
        Assert.Equal(4000, (await ReadOk<StatePage>(await _client.GetAsync($"{DomainPath}/location/ga"))).ProviderCount);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/location/ga/atlanta")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/location")).StatusCode);
    }

    [Fact]
    public async Task Insights_AreAnonymous_AndUnknownScopesAre404()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/specialty/family-medicine/insights")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/specialty/family-medicine/insights?state=GA")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/location/ga/area-insights")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/insights")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/county/13121/county-insights")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/specialty/underwater-basket-weaving/insights")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/county/abc/county-insights")).StatusCode);
    }

    [Fact]
    public async Task UnknownOrMalformedValues_Are404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/specialty/underwater-basket-weaving")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/specialty/family-medicine/ga/nowhere")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/location/zz")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/location/georgia")).StatusCode);
    }
}
