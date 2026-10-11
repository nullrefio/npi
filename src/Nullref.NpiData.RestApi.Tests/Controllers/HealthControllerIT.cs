using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class HealthControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string HealthUrl => $"api/{HealthController.ControllerMainPath}";

    private record SourceDto(string FileKind, string State, int CadenceHours, string? LastSucceededTimestamp, string? DueByTimestamp);
    private record HealthDto(string Status, bool DatabaseReachable, string CheckedTimestamp, List<SourceDto> Sources);

    [Fact]
    public async Task Get_Anonymous_AnswersWithTheDatabaseAndEveryMonitoredSource()
    {
        var health = await ReadOk<HealthDto>(await _client.GetAsync(HealthUrl));

        Assert.True(health.DatabaseReachable);
        Assert.Contains(health.Status, new[] { "Healthy", "Degraded" });
        // appsettings.json monitors these four; the fixture has no OIG or HRSA load, so those two are reported missing.
        Assert.Equal(new[] { "NppesFull", "NppesWeekly", "OigLeie", "HrsaHpsa" }.Order(), health.Sources.Select(x => x.FileKind).Order());
        Assert.Equal("Missing", health.Sources.Single(x => x.FileKind == "OigLeie").State);
        Assert.Equal("Degraded", health.Status);
    }

    [Fact]
    public async Task Get_IsNotVersioned_SoTheVersionedPathIsNotFound()
    {
        var response = await _client.GetAsync($"api/v1/{HealthController.ControllerMainPath}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_CarriesNoProviderData()
    {
        var body = await (await _client.GetAsync(HealthUrl)).Content.ReadAsStringAsync();

        Assert.DoesNotContain("npi", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("lastName", body, StringComparison.OrdinalIgnoreCase);
    }
}
