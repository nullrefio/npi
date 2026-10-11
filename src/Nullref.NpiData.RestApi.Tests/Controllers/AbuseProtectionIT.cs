using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>
/// The protections that stand in for authentication (decision D1): the per-IP rate limiter and the CORS policy.
/// </summary>
public class AbuseProtectionIT
{
    private static readonly string SearchUrl = $"api/v1/{ProviderController.ControllerMainPath}?lastName=smith";

    [Fact]
    public async Task Get_MoreRequestsThanThePermit_Returns429()
    {
        using var factory = new RateLimitedWebApplicationFactory();
        var client = factory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < RateLimitedWebApplicationFactory.Permits + 2; i++)
        {
            statuses.Add((await client.GetAsync(SearchUrl)).StatusCode);
        }

        Assert.Equal(RateLimitedWebApplicationFactory.Permits, statuses.Count(x => x == HttpStatusCode.OK));
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.TooManyRequests));
        Assert.Equal(HttpStatusCode.OK, statuses[0]);
    }

    [Fact]
    public async Task Get_RateLimitedClient_SeesTheLimitOnEveryRoute()
    {
        using var factory = new RateLimitedWebApplicationFactory();
        var client = factory.CreateClient();
        for (var i = 0; i < RateLimitedWebApplicationFactory.Permits; i++)
            await client.GetAsync(SearchUrl);

        var taxonomy = await client.GetAsync($"api/v1/{TaxonomyController.ControllerMainPath}");

        Assert.Equal(HttpStatusCode.TooManyRequests, taxonomy.StatusCode);
    }

    [Fact]
    public async Task BulkBucket_IsSharedByVerifyBatchAndExport_AndBrowsingIsUnaffected()
    {
        using var factory = new BulkLimitedWebApplicationFactory();
        var client = factory.CreateClient();
        var verify = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.VerifyBatchPath}";
        var export = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.ExportPath}?lastName=smith";
        var body = new { rows = new[] { new { npi = Nullref.NpiData.MockData.MockNpis.SmithJane } } };

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(verify, body)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(export)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(verify, body)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(export)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(SearchUrl)).StatusCode);
    }

    [Fact]
    public async Task Post_WatchList_HasItsOwnBucket_AndBrowsingIsUnaffected()
    {
        using var factory = new BulkLimitedWebApplicationFactory();
        var client = factory.CreateClient();
        var body = new { npis = new[] { Nullref.NpiData.MockData.MockNpis.SmithJane } };
        var url = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.ChangesQueryPath}";

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < BulkLimitedWebApplicationFactory.BulkPermits + 2; i++)
        {
            statuses.Add((await client.PostAsJsonAsync(url, body)).StatusCode);
        }

        Assert.Equal(BulkLimitedWebApplicationFactory.BulkPermits, statuses.Count(x => x == HttpStatusCode.OK));
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.TooManyRequests));

        // The exhausted bulk bucket does not touch normal browsing.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(SearchUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.ChangesPath}")).StatusCode);
    }

    [Fact]
    public async Task Get_Health_IsNeverRateLimited()
    {
        using var factory = new RateLimitedWebApplicationFactory();
        var client = factory.CreateClient();
        for (var i = 0; i < RateLimitedWebApplicationFactory.Permits + 2; i++)
            await client.GetAsync(SearchUrl);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 10; i++)
            statuses.Add((await client.GetAsync($"api/{HealthController.ControllerMainPath}")).StatusCode);

        Assert.All(statuses, x => Assert.Equal(HttpStatusCode.OK, x));
    }

    [Theory]
    [InlineData("/api/health", true)]
    [InlineData("/api/health/", true)]
    [InlineData("/API/Health", true)]
    [InlineData("/api/swagger/index.html", true)]
    [InlineData("/api/swagger/swagger-ui-bundle.js", true)]
    [InlineData("/api/swagger/v1/swagger.json", false)]
    [InlineData("/api/v1/provider", false)]
    [InlineData("/api/healthy", false)]
    [InlineData("/", false)]
    public void IsExempt_OnlyTheHealthCheckAndSwaggerAssets(string path, bool expected)
    {
        Assert.Equal(expected, Nullref.NpiData.RestApi.ServiceInstallers.RateLimiterInstaller.IsExempt(path));
    }

    [Fact]
    public async Task Get_WebsiteOrigin_IsAllowedByCors()
    {
        using var factory = new CustomWebApplicationFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, SearchUrl);
        request.Headers.Add("Origin", "http://localhost:5173");

        var response = await client.SendAsync(request);

        Assert.Equal("http://localhost:5173", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Get_OtherOrigin_GetsNoCorsHeader()
    {
        using var factory = new CustomWebApplicationFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, SearchUrl);
        request.Headers.Add("Origin", "http://evil.example");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("GET", true)]
    [InlineData("POST", true)]
    [InlineData("DELETE", false)]
    [InlineData("PUT", false)]
    public async Task Options_Preflight_AllowsOnlyGetAndPost(string method, bool allowed)
    {
        using var factory = new CustomWebApplicationFactory();
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, SearchUrl);
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", method);

        var response = await client.SendAsync(request);

        var listed = response.Headers.TryGetValues("Access-Control-Allow-Methods", out var values)
            && values.SelectMany(x => x.Split(',')).Any(x => string.Equals(x.Trim(), method, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(allowed, listed);
    }
}
