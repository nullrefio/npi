using Microsoft.Extensions.Logging.Abstractions;
using Nullref.Geolocation.ApiGateway.ApiClient;
using Nullref.NpiData.Infrastructure.Geolocation;

namespace Nullref.NpiData.Infrastructure.Tests;

public class ZipGeolocationServiceTests
{
    private static HttpClient Http(Func<HttpRequestMessage, HttpResponseMessage> handler) => new(new Stub(handler));

    private static ZipGeolocationService Service(Func<HttpRequestMessage, HttpResponseMessage> handler, int attempts = 2, bool configured = true)
        => new(configured ? new LocationClient("http://geo.test", Http(handler)) : null,
            new GeolocationSettings { MaxAttempts = attempts, MaxConcurrency = 2 }, NullLogger<ZipGeolocationService>.Instance);

    private static HttpResponseMessage Json(string body, int status = 200)
        => new((System.Net.HttpStatusCode)status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Resolve_returns_coordinates_and_state_and_dedupes_input()
    {
        var calls = 0;
        var svc = Service(r => { calls++; return Json("{\"id\":1,\"name\":\"30301\",\"city\":\"Atlanta\",\"state\":\"GA\",\"latitude\":33.7,\"longitude\":-84.4,\"country\":\"US\"}"); });
        var result = await svc.Resolve(["30301", "30301", " 30301 "]);
        var one = Assert.Single(result);
        Assert.Equal(ZipLookupOutcome.Resolved, one.Outcome);
        Assert.Equal(33.7, one.Latitude);
        Assert.Equal("GA", one.StateCode);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Resolve_maps_404_to_not_found_without_retry()
    {
        var calls = 0;
        var svc = Service(r => { calls++; return Json("{}", 404); });
        var one = Assert.Single(await svc.Resolve(["99999"]));
        Assert.Equal(ZipLookupOutcome.NotFound, one.Outcome);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Resolve_retries_transient_failure_then_reports_unavailable()
    {
        var calls = 0;
        var svc = Service(r => { calls++; return Json("{}", 503); }, attempts: 2);
        var one = Assert.Single(await svc.Resolve(["30301"]));
        Assert.Equal(ZipLookupOutcome.Unavailable, one.Outcome);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Resolve_recovers_when_a_retry_succeeds()
    {
        var calls = 0;
        var svc = Service(r => ++calls == 1 ? Json("{}", 503) : Json("{\"latitude\":1.5,\"longitude\":2.5,\"state\":\"TX\"}"), attempts: 3);
        var one = Assert.Single(await svc.Resolve(["75001"]));
        Assert.Equal(ZipLookupOutcome.Resolved, one.Outcome);
        Assert.Equal(2.5, one.Longitude);
    }

    [Fact]
    public async Task Resolve_without_configuration_is_unavailable()
    {
        var one = Assert.Single(await Service(r => Json("{}"), configured: false).Resolve(["30301"]));
        Assert.Equal(ZipLookupOutcome.Unavailable, one.Outcome);
    }

    [Fact]
    public async Task Resolve_rejects_malformed_zip_without_calling_the_gateway()
    {
        var calls = 0;
        var svc = Service(r => { calls++; return Json("{}"); });
        var one = Assert.Single(await svc.Resolve(["3030"]));
        Assert.Equal(ZipLookupOutcome.NotFound, one.Outcome);
        Assert.Equal(0, calls);
    }

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(handler(request));
    }
}
