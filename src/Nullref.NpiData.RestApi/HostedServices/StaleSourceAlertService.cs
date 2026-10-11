using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.Infrastructure.Ops;

namespace Nullref.NpiData.RestApi.HostedServices;

/// <summary>
/// Raises the "a source went stale" alert (plan W1.3) from the host that serves the data, so it needs no extra machine and
/// no open database port. Each check reads the same freshness the health endpoint reports. A stale source alerts on the day
/// it became stale, then once a week while it stays stale; the (source, week) pairs already announced are remembered in
/// memory so the hourly check does not repeat itself. Never fails the host: an error is logged and the next check tries again.
/// Set <c>Ops:StaleCheckMinutes</c> to 0 to switch it off.
/// </summary>
public sealed class StaleSourceAlertService(
    IServiceScopeFactory scopes,
    SourceCadenceSettings settings,
    IOpsNotifier notifier,
    IConfiguration configuration,
    ILogger<StaleSourceAlertService> logger) : BackgroundService
{
    internal const int DefaultCheckMinutes = 60;

    private readonly HashSet<(ImportFileKindConstants Kind, int Day)> _announced = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var minutes = configuration.GetValue("Ops:StaleCheckMinutes", DefaultCheckMinutes);
        if (minutes <= 0 || settings.Cadences.Count == 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(minutes));
        try
        {
            // The first check comes a minute after start-up, so a deploy does not alert before the database is ready.
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            do
            {
                await CheckOnce(DateTime.UtcNow, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    /// <summary>One check. Returns the sources it raised an alert for.</summary>
    internal async Task<IReadOnlyList<ImportFileKindConstants>> CheckOnce(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var alerted = new List<ImportFileKindConstants>();
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();
            var lastSucceeded = await SourceFreshnessEvaluator.ReadLastSucceeded(context, cancellationToken);
            foreach (var source in SourceFreshnessEvaluator.Evaluate(settings, lastSucceeded, utcNow))
            {
                if (!SourceFreshnessEvaluator.ShouldAlert(source, utcNow))
                {
                    continue;
                }

                var day = (int)Math.Floor((utcNow - source.DueBy!.Value).TotalDays);
                if (!_announced.Add((source.Kind, day)))
                {
                    continue;
                }

                await notifier.NotifyAsync(
                    new OpsAlert(OpsAlertKind.SourceStale, $"{source.Kind} is stale", $"Last loaded {source.LastSucceeded:yyyy-MM-dd}; expected every {source.Cadence.TotalDays:N0} days."),
                    cancellationToken);
                alerted.Add(source.Kind);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The stale-source check failed; it will try again at the next interval");
        }

        return alerted;
    }
}
