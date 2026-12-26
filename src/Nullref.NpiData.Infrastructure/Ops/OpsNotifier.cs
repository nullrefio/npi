using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace Nullref.NpiData.Infrastructure.Ops;

/// <summary>What an operator is alerted about (plan W1.3).</summary>
public enum OpsAlertKind
{
    Unknown = 0,
    ImportFailed = 1,
    SourceStale = 2,
    UnmatchedJump = 3,
    BackupFailed = 4,
    DiskLow = 5,
    MassChange = 6,
}

/// <summary>One alert: a short title and the detail an operator needs to act on it. Never put provider data in either.</summary>
public sealed record OpsAlert(OpsAlertKind Kind, string Title, string Detail = "");

/// <summary>Sends alerts to the operator. Implementations must never throw: an alert that cannot be sent must not fail the run it reports on.</summary>
public interface IOpsNotifier
{
    Task NotifyAsync(OpsAlert alert, CancellationToken cancellationToken = default);
}

/// <summary>The <c>Ops</c> configuration section.</summary>
public sealed class OpsSettings
{
    public const string SectionName = "Ops";

    /// <summary>A Slack-style incoming webhook (or an email relay accepting the same JSON). Empty: alerts are only logged. Treat it as a secret.</summary>
    public string? WebhookUrl { get; set; }

    /// <summary>Folders whose disk is checked by <c>check-health</c>. A folder that does not exist on this machine is skipped.</summary>
    public string[] DiskPaths { get; set; } = [];

    /// <summary>The free-space share below which a disk raises an alert.</summary>
    public int DiskMinFreePercent { get; set; } = 15;
}

/// <summary>The notifier used when no webhook is configured: the alert goes to the log and nowhere else.</summary>
public sealed class LogOnlyOpsNotifier(ILogger logger) : IOpsNotifier
{
    public Task NotifyAsync(OpsAlert alert, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("ALERT {Kind}: {Title} {Detail}", alert.Kind, alert.Title, alert.Detail);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Posts <c>{"text": "..."}</c> to the configured webhook (the shape Slack incoming webhooks and most relays take).
/// Every failure is logged and swallowed. The webhook address is never logged.
/// </summary>
public sealed class WebhookOpsNotifier(HttpClient http, Uri webhook, ILogger logger) : IOpsNotifier
{
    internal const int MaxTextLength = 3000;

    public async Task NotifyAsync(OpsAlert alert, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("ALERT {Kind}: {Title} {Detail}", alert.Kind, alert.Title, alert.Detail);
        try
        {
            using var response = await http.PostAsJsonAsync(webhook, new { text = Format(alert) }, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("The alert webhook answered {Status}; the alert was only logged", (int)response.StatusCode);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            // The message of an HttpRequestException can carry the URL, so only the type is logged.
            logger.LogWarning("The alert webhook could not be reached ({ExceptionType}); the alert was only logged", ex.GetType().Name);
        }
    }

    internal static string Format(OpsAlert alert)
    {
        var text = $"[npidata {alert.Kind}] {alert.Title}" + (string.IsNullOrWhiteSpace(alert.Detail) ? string.Empty : $"\n{alert.Detail}");
        return text.Length <= MaxTextLength ? text : text[..MaxTextLength];
    }
}

public static class OpsNotifier
{
    /// <summary>Builds the notifier the configuration asks for: the webhook when <c>Ops:WebhookUrl</c> is a valid http(s) address, else log only.</summary>
    public static IOpsNotifier Create(IConfiguration configuration, ILogger logger, HttpMessageHandler? handler = null)
    {
        var settings = configuration.GetSection(OpsSettings.SectionName).Get<OpsSettings>() ?? new OpsSettings();
        if (string.IsNullOrWhiteSpace(settings.WebhookUrl))
        {
            return new LogOnlyOpsNotifier(logger);
        }

        if (!Uri.TryCreate(settings.WebhookUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            logger.LogWarning("Ops:WebhookUrl is not an http(s) address; alerts are only logged");
            return new LogOnlyOpsNotifier(logger);
        }

        var http = handler is null ? new HttpClient() : new HttpClient(handler);
        http.Timeout = TimeSpan.FromSeconds(10);
        return new WebhookOpsNotifier(http, uri, logger);
    }
}

/// <summary>When a source's unmatched count is a sign that its file format changed.</summary>
public static class UnmatchedSpike
{
    public const int Factor = 3;

    /// <summary>A floor, so 2 unmatched rows after 0 is not an alarm.</summary>
    public const int Minimum = 100;

    public static bool IsSpike(int previous, int current) => current >= Minimum && current > (long)Factor * previous;
}

/// <summary>The low-disk rule (plan W1.3): alert when the free share of a disk falls below a threshold.</summary>
public static class DiskSpace
{
    public static bool IsLow(long freeBytes, long totalBytes, int minFreePercent) =>
        totalBytes > 0 && freeBytes * 100.0 / totalBytes < minFreePercent;

    /// <summary>Free and total bytes of the disk holding <paramref name="path"/>, or null when the folder does not exist here or the disk cannot be read.</summary>
    public static (long Free, long Total)? Probe(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return null;
            }

            var drive = new DriveInfo(Path.GetFullPath(path));
            return (drive.AvailableFreeSpace, drive.TotalSize);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
