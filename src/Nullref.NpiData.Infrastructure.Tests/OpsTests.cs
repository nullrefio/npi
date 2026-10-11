using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Nullref.NpiData.Infrastructure.Ops;

namespace Nullref.NpiData.Infrastructure.Tests;

public class OpsTests
{
    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return await respond(request);
        }
    }

    private static IConfiguration Config(string? url) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Ops:WebhookUrl"] = url })
        .Build();

    [Fact]
    public async Task Webhook_PostsTheAlertAsJsonText()
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var notifier = OpsNotifier.Create(Config("https://hooks.example/abc"), NullLogger.Instance, handler);

        await notifier.NotifyAsync(new OpsAlert(OpsAlertKind.SourceStale, "OigLeie is stale", "Last loaded 2026-08-01."));

        var body = Assert.Single(handler.Bodies);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var text = json.RootElement.GetProperty("text").GetString();
        Assert.Contains("SourceStale", text);
        Assert.Contains("OigLeie is stale", text);
        Assert.Contains("Last loaded 2026-08-01.", text);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Webhook_AnErrorAnswer_DoesNotThrow(HttpStatusCode status)
    {
        var notifier = OpsNotifier.Create(Config("https://hooks.example/abc"), NullLogger.Instance, new Handler(_ => Task.FromResult(new HttpResponseMessage(status))));

        await notifier.NotifyAsync(new OpsAlert(OpsAlertKind.ImportFailed, "failed"));
    }

    [Fact]
    public async Task Webhook_AnUnreachableHost_DoesNotThrow()
    {
        var notifier = OpsNotifier.Create(Config("https://hooks.example/abc"), NullLogger.Instance, new Handler(_ => throw new HttpRequestException("secret-url-in-message")));

        await notifier.NotifyAsync(new OpsAlert(OpsAlertKind.ImportFailed, "failed"));
    }

    [Fact]
    public async Task Webhook_ATimeout_DoesNotThrow()
    {
        var notifier = OpsNotifier.Create(Config("https://hooks.example/abc"), NullLogger.Instance, new Handler(_ => throw new TaskCanceledException()));

        await notifier.NotifyAsync(new OpsAlert(OpsAlertKind.ImportFailed, "failed"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("ftp://hooks.example/abc")]
    public void Create_NoUsableWebhook_LogsOnly(string? url)
    {
        Assert.IsType<LogOnlyOpsNotifier>(OpsNotifier.Create(Config(url), NullLogger.Instance));
    }

    [Fact]
    public void Create_AnHttpsWebhook_PostsToIt()
    {
        Assert.IsType<WebhookOpsNotifier>(OpsNotifier.Create(Config("https://hooks.example/abc"), NullLogger.Instance));
    }

    [Fact]
    public async Task LogOnly_Completes()
    {
        await new LogOnlyOpsNotifier(NullLogger.Instance).NotifyAsync(new OpsAlert(OpsAlertKind.DiskLow, "low"));
    }

    [Fact]
    public void Format_CutsAVeryLongDetail()
    {
        var text = WebhookOpsNotifier.Format(new OpsAlert(OpsAlertKind.ImportFailed, "t", new string('x', 10_000)));

        Assert.Equal(WebhookOpsNotifier.MaxTextLength, text.Length);
    }

    [Theory]
    [InlineData(0, 99, false)]       // below the floor
    [InlineData(0, 100, true)]       // from nothing to the floor
    [InlineData(100, 300, false)]    // exactly 3x is not "more than 3x"
    [InlineData(100, 301, true)]
    [InlineData(5000, 12000, false)]
    [InlineData(5000, 15001, true)]
    [InlineData(int.MaxValue, int.MaxValue, false)]
    public void UnmatchedSpike_IsMoreThanThreeTimesThePreviousRun(int previous, int current, bool expected)
    {
        Assert.Equal(expected, UnmatchedSpike.IsSpike(previous, current));
    }

    [Theory]
    [InlineData(14, 100, true)]
    [InlineData(15, 100, false)]     // at the threshold is fine
    [InlineData(16, 100, false)]
    [InlineData(0, 100, true)]
    [InlineData(0, 0, false)]        // an unreadable disk is not "low"
    public void DiskSpace_IsLowBelowTheThreshold(long free, long total, bool expected)
    {
        Assert.Equal(expected, DiskSpace.IsLow(free, total, 15));
    }

    [Fact]
    public void DiskSpace_Probe_AFolderThatDoesNotExistIsSkipped()
    {
        Assert.Null(DiskSpace.Probe(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
    }

    [Fact]
    public void DiskSpace_Probe_AnExistingFolderReportsItsDisk()
    {
        var disk = DiskSpace.Probe(Path.GetTempPath());

        Assert.NotNull(disk);
        Assert.True(disk!.Value.Total > 0);
        Assert.InRange(disk.Value.Free, 0, disk.Value.Total);
    }
}
