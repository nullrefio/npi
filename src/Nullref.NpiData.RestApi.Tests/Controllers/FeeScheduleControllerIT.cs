using System.Net;
using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class FeeScheduleControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{FeeScheduleController.ControllerMainPath}";

    private record ItemsDto<T>(List<T> Items);

    private record LocalityDto(string CarrierNumber, string LocalityCode, string Name, string? State, int CountyCount, decimal? NonFacilityAmount, decimal? FacilityAmount, decimal? PreviousNonFacilityAmount);

    private record CodeDto(string HcpcsCode, int Year, int? PreviousYear, string? Description, List<int> Years, List<LocalityDto> Localities);

    private record CountyAmountDto(string CountyFips, decimal? NonFacilityAmount, decimal? FacilityAmount);

    [Fact]
    public async Task GetCode_IsAnonymous_AndListsTheLocalities()
    {
        var code = await ReadOk<CodeDto>(await _client.GetAsync($"{DomainPath}/99213"));

        Assert.Equal(2026, code.Year);
        Assert.Equal(2025, code.PreviousYear);
        Assert.Equal(3, code.Localities.Count);
        Assert.Equal(88.00m, code.Localities.Single(x => x.State == "GA").PreviousNonFacilityAmount);
    }

    [Fact]
    public async Task GetCode_ListsOnlyTheLocalitiesThatPriceTheCode()
    {
        var code = await ReadOk<CodeDto>(await _client.GetAsync($"{DomainPath}/99214"));
        Assert.Equal("99214", code.HcpcsCode);
        Assert.Equal(2, code.Localities.Count);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/g0439")).StatusCode);
    }

    [Fact]
    public async Task GetCode_AnUnpricedCode_Is404_AndAMalformedOneIsNotRouted()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/Z9999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/9921")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/992134")).StatusCode);
    }

    [Fact]
    public async Task GetCode_AYearNotLoaded_Is404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/99213?year=2019")).StatusCode);

    [Theory]
    [InlineData("1800")]
    [InlineData("abc")]
    public async Task GetCode_ABadYear_IsRejected(string year)
        => Assert.Contains((await _client.GetAsync($"{DomainPath}/99213?year={year}")).StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity });

    [Fact]
    public async Task GetCountyAmounts_ReturnsTheLocalityAmountPerCounty()
    {
        var list = await ReadOk<ItemsDto<CountyAmountDto>>(await _client.GetAsync($"{DomainPath}/99213/county-amounts"));

        Assert.Equal(["13121", "17031", "48453"], list.Items.Select(x => x.CountyFips).ToList());
        Assert.Equal(90.00m, list.Items.Single(x => x.CountyFips == "13121").NonFacilityAmount);
    }

    [Fact]
    public async Task ProviderGet_TopServicesCarryTheMedicareRate()
    {
        var raw = await (await _client.GetAsync($"{BaseApiUrl}provider/{MockNpis.SmithJane}")).Content.ReadAsStringAsync();
        Assert.Contains("\"medicareRate\"", raw);
        Assert.Contains("\"localityName\":\"ATLANTA\"", raw);
    }
}
