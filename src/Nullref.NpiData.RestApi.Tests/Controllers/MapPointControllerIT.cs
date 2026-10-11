using System.Net;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class MapPointControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{MapPointController.ControllerMainPath}";

    private record ItemsDto<T>(List<T> Items);

    private record PointDto(string Id, string Name, string? Detail, string? Ccn, double Latitude, double Longitude);

    [Fact]
    public async Task GetLayer_IsAnonymous_AndNamesAreMatchedWithoutCase()
    {
        var points = await ReadOk<ItemsDto<PointDto>>(await _client.GetAsync($"{DomainPath}/Hrsa340B"));
        Assert.Equal(["DSH110001", "FQHC30001"], points.Items.Select(x => x.Id).ToList());

        var va = await ReadOk<ItemsDto<PointDto>>(await _client.GetAsync($"{DomainPath}/vafacilities"));
        Assert.Equal(["vha_508", "vha_549"], va.Items.Select(x => x.Id).ToList());
    }

    [Fact]
    public async Task GetLayer_AnUnknownLayer_Is422()
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/hospitals")).StatusCode);
}
