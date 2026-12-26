using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class AreaControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{AreaController.ControllerMainPath}";

    private record ItemsDto<T>(List<T> Items);

    private record DemographicsDto(int SurveyYear, int? Population, decimal? Percent65Plus);

    private record CbsaDto(string CbsaCode, string CbsaTitle, string MetroType);

    private record SupplyLineDto(string TaxonomyGroup, int ProviderCount, decimal? Per100k, decimal? StatePer100k);

    private record WageDto(string SocCode, string OccupationTitle, int Year, decimal? AnnualMedian);

    private record CountyDto(string CountyFips, string? CountyName, DemographicsDto? Demographics, CbsaDto? Cbsa, List<SupplyLineDto> Supply, List<WageDto> Wages);

    private record CountySupplyDto(string CountyFips, int ProviderCount, decimal? Per100k);

    private record GroupDto(string Name);

    [Fact]
    public async Task GetCounty_IsAnonymous_AndReturnsThePlace()
    {
        var county = await ReadOk<CountyDto>(await _client.GetAsync($"{DomainPath}/13121"));

        Assert.Equal("Fulton County", county.CountyName);
        Assert.Equal(1_066_710, county.Demographics!.Population);
        Assert.Equal("Metro", county.Cbsa!.MetroType);
        Assert.Contains(county.Supply, x => x.TaxonomyGroup == "Primary care" && x.Per100k > 0);
        Assert.Contains(county.Wages, x => x.SocCode == "29-1171" && x.AnnualMedian == 122_180m);
    }

    [Fact]
    public async Task GetCounty_SerializesTheMetroTypeAsAName()
    {
        var raw = await (await _client.GetAsync($"{DomainPath}/13121")).Content.ReadAsStringAsync();
        Assert.Contains("\"metroType\":\"Metro\"", raw);
    }

    [Theory]
    [InlineData("1312")]
    [InlineData("1312a")]
    [InlineData("131211")]
    public async Task GetCounty_BadFips_IsNotRouted(string fips)
        => Assert.Equal(System.Net.HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{fips}")).StatusCode);

    [Fact]
    public async Task GetCountySupply_ReturnsOneRowPerCountyForTheField()
    {
        var list = await ReadOk<ItemsDto<CountySupplyDto>>(await _client.GetAsync($"{DomainPath}/{AreaController.CountySupplyPath}?taxonomyGroup=Primary%20care"));

        Assert.Contains(list.Items, x => x.CountyFips == "13121" && x.ProviderCount > 0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?taxonomyGroup=Astrology")]
    public async Task GetCountySupply_MissingOrUnknownField_Returns422(string query)
        => Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/{AreaController.CountySupplyPath}{query}")).StatusCode);

    [Fact]
    public async Task GetSupplyGroup_ListsTheFields()
    {
        var list = await ReadOk<ItemsDto<GroupDto>>(await _client.GetAsync($"{DomainPath}/{AreaController.SupplyGroupPath}"));

        Assert.Contains(list.Items, x => x.Name == "Primary care");
        Assert.Equal(TaxonomyGroups.All.Count, list.Items.Count);
    }

    [Fact]
    public async Task Provider_CarriesTheAreaContext()
    {
        var raw = await (await _client.GetAsync($"{BaseApiUrl}provider/{MockNpis.SmithJane}")).Content.ReadAsStringAsync();

        Assert.Contains("\"areaContext\":{\"countyFips\":\"13121\"", raw);
        Assert.Contains("\"supplyGroup\":\"Primary care\"", raw);
    }
}
