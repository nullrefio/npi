using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Middleware;

/// <summary>
/// <c>SecurityHeadersMiddleware</c> sets its headers in a <c>Response.OnStarting</c> callback, which only a real
/// server pipeline fires, so this runs through the test host. The error cases matter as much as the success one.
/// </summary>
public class SecurityHeadersMiddlewareTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string BaseApiUrl = "api/v1/";

    private readonly HttpClient _client;

    public SecurityHeadersMiddlewareTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    public static TheoryData<string, HttpStatusCode> Requests => new()
    {
        { $"{BaseApiUrl}{ProviderController.ControllerMainPath}?lastName=smith", HttpStatusCode.OK },
        { $"{BaseApiUrl}{ProviderController.ControllerMainPath}/{MockNpis.SmithJane}", HttpStatusCode.OK },
        { $"{BaseApiUrl}{ProviderController.ControllerMainPath}/1234567893", HttpStatusCode.NotFound },
        { $"{BaseApiUrl}{ProviderController.ControllerMainPath}?lastName=smith&pageSize=101", HttpStatusCode.UnprocessableEntity },
    };

    [Theory]
    [MemberData(nameof(Requests))]
    public async Task InvokeAsync_AnyResponse_CarriesTheSecurityHeaders(string url, HttpStatusCode expectedStatus)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("same-site", Header(response, "Cross-Origin-Resource-Policy"));
    }

    private static string? Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? values.Single()
            : null;
}
