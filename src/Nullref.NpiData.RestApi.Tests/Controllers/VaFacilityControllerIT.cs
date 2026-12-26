using System.Net;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class VaFacilityControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{VaFacilityController.ControllerMainPath}";

    private record VaDto(string VaFacilityId, string Name, string? Classification, string? State, double? Latitude);

    [Fact]
    public async Task Get_IsAnonymous_AndSearchesWithRepeatedStateKeys()
    {
        var page = await ReadOk<PagedResponse<VaDto>>(await _client.GetAsync($"{DomainPath}?search=atlanta&stateFilter=GA&stateFilter=TX"));
        Assert.Equal(2, page.TotalItems);
        Assert.Equal("Atlanta VA Clinic (no location)", page.Items.First().Name);
    }

    [Fact]
    public async Task GetVaFacility_ReturnsOne_AndAnUnknownIdIs404()
    {
        var facility = await ReadOk<VaDto>(await _client.GetAsync($"{DomainPath}/vha_508"));
        Assert.Equal("Atlanta VA Medical Center", facility.Name);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/vha_000")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/vha-508")).StatusCode);
    }

    [Fact]
    public async Task Get_AnOverlargePageSize_Is422() =>
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?pageSize=500")).StatusCode);
}
