using Microsoft.Extensions.Logging;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.DataStorage.Services.Core.Features.Health.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Health.Services;

public interface IHealthService
{
    /// <summary>The database state and every monitored source's freshness. Never throws for an unreachable database: it answers Unhealthy.</summary>
    [QueryMethod]
    Task<HealthModel> Get();
}

/// <summary>
/// The platform's health (plan W1.2). Healthy: the database answers and every source in <c>SourceCadence</c> has loaded
/// within its cadence. Degraded: some source is stale or has never loaded. Unhealthy: the database cannot be reached.
/// </summary>
[ScopedLifetime]
public class HealthService : ServiceBase, IHealthService
{
    private readonly SourceCadenceSettings _settings;

    public HealthService(IServiceConfiguration serviceConfiguration, SourceCadenceSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<HealthModel> Get()
    {
        var now = _dateService.CurrentDate;
        IReadOnlyDictionary<ImportFileKindConstants, DateTime>? lastSucceeded = null;
        try
        {
            if (await _context.Database.CanConnectAsync())
            {
                lastSucceeded = await SourceFreshnessEvaluator.ReadLastSucceeded(_context);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The health check could not read the database");
        }

        if (lastSucceeded is null)
        {
            return new HealthModel
            {
                Status = HealthStatusConstants.Unhealthy,
                DatabaseReachable = false,
                CheckedTimestamp = now.ToLocalDateTime(),
            };
        }

        var sources = SourceFreshnessEvaluator.Evaluate(_settings, lastSucceeded, now);
        return new HealthModel
        {
            Status = SourceFreshnessEvaluator.Overall(true, sources),
            DatabaseReachable = true,
            CheckedTimestamp = now.ToLocalDateTime(),
            Sources = sources.Select(x => new HealthSourceModel
            {
                FileKind = x.Kind,
                State = x.State,
                CadenceHours = (int)x.Cadence.TotalHours,
                LastSucceededTimestamp = x.LastSucceeded?.ToLocalDateTime(),
                DueByTimestamp = x.DueBy?.ToLocalDateTime(),
            }).ToList(),
        };
    }
}
