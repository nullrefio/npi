using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using DbEntity = Nullref.NpiData.DataStorage.Entity;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.Infrastructure.Ops;
using Nullref.NpiData.RestApi.HostedServices;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>The stale-source alert (plan W1.3): what it announces, and that it never repeats itself or fails the host.</summary>
public class StaleSourceAlertServiceTests
{
    private static readonly DateTime Now = new(2026, 10, 11, 12, 0, 0, DateTimeKind.Utc);

    private sealed class RecordingNotifier : IOpsNotifier
    {
        public List<OpsAlert> Alerts { get; } = [];

        public Task NotifyAsync(OpsAlert alert, CancellationToken cancellationToken = default)
        {
            Alerts.Add(alert);
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingNotifier : IOpsNotifier
    {
        public Task NotifyAsync(OpsAlert alert, CancellationToken cancellationToken = default) => throw new InvalidOperationException("boom");
    }

    private static (StaleSourceAlertService Service, RecordingNotifier Notifier, DataContext Context) Build(params (string, string)[] cadences)
        => Build(null, cadences);

    private static (StaleSourceAlertService Service, RecordingNotifier Notifier, DataContext Context) Build(IOpsNotifier? custom, params (string, string)[] cadences)
    {
        var databaseName = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddDbContext<DataContext>(o => o.UseInMemoryDatabase(databaseName));
        services.AddScoped<IContextStartup>(_ => new ContextStartup("test"));
        var provider = services.BuildServiceProvider();
        var context = provider.GetRequiredService<DataContext>();
        context.Database.EnsureCreated();
        var notifier = new RecordingNotifier();
        var settings = SourceCadenceSettings.Parse(cadences.ToDictionary(x => x.Item1, x => x.Item2));
        var service = new StaleSourceAlertService(provider.GetRequiredService<IServiceScopeFactory>(), settings, custom ?? notifier, new ConfigurationBuilder().Build(), NullLogger<StaleSourceAlertService>.Instance);
        return (service, notifier, context);
    }

    private static void AddRun(DataContext context, ImportFileKindConstants kind, DateTime finished)
    {
        context.ImportRun.Add(new DbEntity.ImportRun
        {
            FileName = "f.csv",
            FileKind = kind,
            FileSizeBytes = 1,
            StartedTimestamp = finished.AddMinutes(-1),
            FinishedTimestamp = finished,
            Status = ImportRunStatusConstants.Succeeded,
        });
        context.SaveChanges();
    }

    [Fact]
    public async Task CheckOnce_ASourceThatJustWentStale_Alerts_Once()
    {
        var (service, notifier, context) = Build(("OigLeie", "35d"));
        AddRun(context, ImportFileKindConstants.OigLeie, Now.AddDays(-35).AddHours(-2));

        var first = await service.CheckOnce(Now);
        var second = await service.CheckOnce(Now.AddHours(1));

        Assert.Equal(ImportFileKindConstants.OigLeie, Assert.Single(first));
        Assert.Empty(second);
        var alert = Assert.Single(notifier.Alerts);
        Assert.Equal(OpsAlertKind.SourceStale, alert.Kind);
        Assert.Contains("OigLeie", alert.Title);
    }

    [Fact]
    public async Task CheckOnce_AStaleSource_RemindsAgainAWeekLater_ButNotInBetween()
    {
        var (service, notifier, context) = Build(("OigLeie", "35d"));
        AddRun(context, ImportFileKindConstants.OigLeie, Now.AddDays(-35).AddHours(-2));

        await service.CheckOnce(Now);
        await service.CheckOnce(Now.AddDays(3));
        await service.CheckOnce(Now.AddDays(7));

        Assert.Equal(2, notifier.Alerts.Count);
    }

    [Fact]
    public async Task CheckOnce_FreshOrNeverLoadedSources_DoNotAlert()
    {
        var (service, notifier, context) = Build(("OigLeie", "35d"), ("HrsaHpsa", "8d"));
        AddRun(context, ImportFileKindConstants.OigLeie, Now.AddDays(-1));

        await service.CheckOnce(Now);

        Assert.Empty(notifier.Alerts);
    }

    [Fact]
    public async Task CheckOnce_ANotifierThatThrows_DoesNotFailTheHost()
    {
        var (service, _, context) = Build(new ThrowingNotifier(), ("OigLeie", "35d"));
        AddRun(context, ImportFileKindConstants.OigLeie, Now.AddDays(-35).AddHours(-2));

        var alerted = await service.CheckOnce(Now);

        Assert.Empty(alerted);
    }
}
