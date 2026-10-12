using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.Infrastructure.Ops;

namespace Nullref.NpiData.Import;

/// <summary>
/// The checks that feed the operator's alerts (plan W1.3): source freshness, free disk space, and the jump in unmatched rows
/// that usually means a publisher changed a file's layout. Nothing here reads provider data; an alert carries source names,
/// dates and counts only.
/// </summary>
public static class OpsChecks
{
    /// <summary>Exit code of <c>check-health</c> when a source is stale or missing or a disk is low.</summary>
    public const int NeedsAttentionExitCode = 7;

    /// <summary>
    /// <c>check-health</c>: prints each monitored source's freshness and each configured disk, and raises an alert for a source
    /// that just went stale (then weekly while it stays stale) and for a disk below the threshold. Meant to run once a day.
    /// </summary>
    public static async Task<int> CheckHealth(IConfiguration configuration, string connectionString, IOpsNotifier notifier, DateTime utcNow, TextWriter output, CancellationToken cancellationToken = default)
    {
        var settings = SourceCadenceSettings.From(configuration);
        var ops = configuration.GetSection(OpsSettings.SectionName).Get<OpsSettings>() ?? new OpsSettings();
        var needsAttention = false;

        var lastSucceeded = await ReadLastSucceeded(connectionString, cancellationToken);
        foreach (var source in SourceFreshnessEvaluator.Evaluate(settings, lastSucceeded, utcNow))
        {
            output.WriteLine($"SOURCE {source.Kind,-26} {source.State,-8} last {(source.LastSucceeded is { } l ? l.ToString("yyyy-MM-dd HH:mm") : "never")} cadence {source.Cadence.TotalHours:N0} h");
            needsAttention |= source.State != SourceFreshnessConstants.Fresh;
            if (SourceFreshnessEvaluator.ShouldAlert(source, utcNow))
            {
                await notifier.NotifyAsync(
                    new OpsAlert(OpsAlertKind.SourceStale, $"{source.Kind} is stale", $"Last loaded {source.LastSucceeded:yyyy-MM-dd}; expected every {source.Cadence.TotalDays:N0} days."),
                    cancellationToken);
            }
        }

        foreach (var path in ops.DiskPaths)
        {
            if (DiskSpace.Probe(path) is not { } disk)
            {
                output.WriteLine($"DISK   {path} (not on this machine, skipped)");
                continue;
            }

            var low = DiskSpace.IsLow(disk.Free, disk.Total, ops.DiskMinFreePercent);
            output.WriteLine($"DISK   {path} {disk.Free * 100.0 / disk.Total:N1}% free{(low ? " LOW" : string.Empty)}");
            if (low)
            {
                needsAttention = true;
                await notifier.NotifyAsync(
                    new OpsAlert(OpsAlertKind.DiskLow, $"Low disk space on {path}", $"{disk.Free * 100.0 / disk.Total:N1}% free; the alert threshold is {ops.DiskMinFreePercent}%."),
                    cancellationToken);
            }
        }

        return needsAttention ? NeedsAttentionExitCode : 0;
    }

    /// <summary>
    /// The two latest successful runs to compare. Every state Medicaid list is recorded under one kind, so for that kind only runs of the same list (the same
    /// source URL as the latest run, each state importer has its own) are compared: another state's file is no baseline.
    /// </summary>
    internal static string SpikeQuery(ImportFileKindConstants kind) => kind == ImportFileKindConstants.StateMedicaidExclusion
        ? "SELECT unmatched FROM public.import_run WHERE file_kind = @kind AND status = 2 AND source_url IS NOT DISTINCT FROM (SELECT source_url FROM public.import_run WHERE file_kind = @kind AND status = 2 ORDER BY finished_timestamp DESC, id DESC LIMIT 1) ORDER BY finished_timestamp DESC, id DESC LIMIT 2"
        : "SELECT unmatched FROM public.import_run WHERE file_kind = @kind AND status = 2 ORDER BY finished_timestamp DESC, id DESC LIMIT 2";

    /// <summary>The finish time of the last succeeded run of each source kind, straight from <c>import_run</c>.</summary>
    public static async Task<IReadOnlyDictionary<ImportFileKindConstants, DateTime>> ReadLastSucceeded(string connectionString, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<ImportFileKindConstants, DateTime>();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT file_kind, MAX(finished_timestamp) FROM public.import_run WHERE status = 2 AND finished_timestamp IS NOT NULL GROUP BY file_kind",
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var finished = reader.GetDateTime(1);
            result[(ImportFileKindConstants)reader.GetInt32(0)] = finished.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(finished, DateTimeKind.Utc) : finished.ToUniversalTime();
        }

        return result;
    }

    /// <summary>
    /// After a source loads: when its unmatched count jumped to more than three times the previous run's (and at least
    /// <see cref="UnmatchedSpike.Minimum"/>), raises an alert. A publisher that changed a column or a key format shows up
    /// this way before anyone reads a number. Never throws: an alert that cannot be sent must not fail the load.
    /// </summary>
    public static async Task CheckUnmatchedSpike(string connectionString, ImportFileKindConstants kind, IOpsNotifier notifier, ILogger logger, CancellationToken cancellationToken = default)
    {
        try
        {
            var counts = new List<int>();
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                SpikeQuery(kind),
                connection);
            command.Parameters.AddWithValue("kind", (int)kind);
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    counts.Add(reader.GetInt32(0));
                }
            }

            if (counts.Count == 2 && UnmatchedSpike.IsSpike(previous: counts[1], current: counts[0]))
            {
                await notifier.NotifyAsync(
                    new OpsAlert(OpsAlertKind.UnmatchedJump, $"{kind}: unmatched rows jumped", $"{counts[0]:N0} unmatched rows, up from {counts[1]:N0} in the previous run. The file's layout or key format may have changed."),
                    cancellationToken);
            }
        }
        catch (Exception ex) when (ex is NpgsqlException or InvalidOperationException)
        {
            logger.LogWarning("The unmatched-rows check for {Kind} could not run ({ExceptionType})", kind, ex.GetType().Name);
        }
    }
}
