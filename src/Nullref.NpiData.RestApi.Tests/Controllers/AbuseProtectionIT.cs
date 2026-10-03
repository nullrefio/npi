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
