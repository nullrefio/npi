using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.DataStorage.Services.Core.Features.Health.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary><c>GET api/health</c> at the service level (plan W1.2).</summary>
public class HealthServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private HealthService Service(params (string, string)[] cadences)
        => GetService<HealthService>(SourceCadenceSettings.Parse(cadences.ToDictionary(x => x.Item1, x => x.Item2)));

    private void AddRun(ImportFileKindConstants kind, ImportRunStatusConstants status, DateTime finished)
    {
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = $"{kind}-{finished:yyyyMMdd}.csv",
            FileKind = kind,
            FileSizeBytes = 1,
            StartedTimestamp = finished.AddMinutes(-5),
            FinishedTimestamp = status == ImportRunStatusConstants.Running ? null : finished,
            Status = status,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private DateTime Now => dateService.CurrentDate;

    [Fact]
    public async Task Get_NothingMonitored_IsHealthy()
    {
        var health = await Service().Get();

        Assert.Equal(HealthStatusConstants.Healthy, health.Status);
        Assert.True(health.DatabaseReachable);
        Assert.Empty(health.Sources);
    }

    [Fact]
    public async Task Get_EverySourceWithinItsCadence_IsHealthy()
    {
        AddRun(ImportFileKindConstants.OigLeie, ImportRunStatusConstants.Succeeded, Now.AddDays(-2));

        var health = await Service(("OigLeie", "35d")).Get();

        Assert.Equal(HealthStatusConstants.Healthy, health.Status);
        var source = Assert.Single(health.Sources);
        Assert.Equal(ImportFileKindConstants.OigLeie, source.FileKind);
        Assert.Equal(SourceFreshnessConstants.Fresh, source.State);
        Assert.Equal(35 * 24, source.CadenceHours);
        Assert.NotNull(source.LastSucceededTimestamp);
        Assert.NotNull(source.DueByTimestamp);
    }

    [Fact]
    public async Task Get_AStaleSource_IsDegraded()
    {
        AddRun(ImportFileKindConstants.HrsaHpsa, ImportRunStatusConstants.Succeeded, Now.AddDays(-30));

        var health = await Service(("HrsaHpsa", "8d")).Get();

        Assert.Equal(HealthStatusConstants.Degraded, health.Status);
        Assert.True(health.DatabaseReachable);
        Assert.Equal(SourceFreshnessConstants.Stale, Assert.Single(health.Sources).State);
    }

    [Fact]
    public async Task Get_AFailedOrRunningLoadDoesNotCount_SoTheSourceIsMissing()
    {
        AddRun(ImportFileKindConstants.OigLeie, ImportRunStatusConstants.Failed, Now.AddDays(-1));
        AddRun(ImportFileKindConstants.OigLeie, ImportRunStatusConstants.Running, Now.AddDays(-1));

        var health = await Service(("OigLeie", "35d")).Get();

        Assert.Equal(HealthStatusConstants.Degraded, health.Status);
        var source = Assert.Single(health.Sources);
        Assert.Equal(SourceFreshnessConstants.Missing, source.State);
        Assert.Null(source.LastSucceededTimestamp);
        Assert.Null(source.DueByTimestamp);
    }

    [Fact]
    public async Task Get_ANewerFailedRunDoesNotHideTheLastSuccess()
    {
        AddRun(ImportFileKindConstants.OigLeie, ImportRunStatusConstants.Succeeded, Now.AddDays(-3));
        AddRun(ImportFileKindConstants.OigLeie, ImportRunStatusConstants.Failed, Now.AddDays(-1));

        var health = await Service(("OigLeie", "35d")).Get();

        Assert.Equal(SourceFreshnessConstants.Fresh, Assert.Single(health.Sources).State);
    }

    [Fact]
    public async Task Get_DatabaseDown_IsUnhealthy_AndDoesNotThrow()
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2;Command Timeout=2;Pooling=false")
            .Options;
        await using var down = new DataContext(new ContextStartup("test-user"), options);
        var configuration = new ServiceConfiguration(down, NullLoggerFactory.Instance, userContext, new NoCacheProvider(), dateService);
        var service = new HealthService(configuration, SourceCadenceSettings.Parse(new Dictionary<string, string> { ["OigLeie"] = "35d" }));

        var health = await service.Get();

        Assert.Equal(HealthStatusConstants.Unhealthy, health.Status);
        Assert.False(health.DatabaseReachable);
        Assert.Empty(health.Sources);
    }
}
