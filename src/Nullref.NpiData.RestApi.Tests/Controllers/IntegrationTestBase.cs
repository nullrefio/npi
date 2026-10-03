namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>
/// Base class for controller integration tests: one <see cref="CustomWebApplicationFactory"/> (and so one seeded
/// in-memory database) per concrete test class, shared across its cases via <see cref="IClassFixture{TFixture}"/>.
/// The client sends no credentials: nothing here is protected.
/// </summary>
public abstract class IntegrationTestBase : IClassFixture<CustomWebApplicationFactory>
{
    protected const string BaseApiUrl = "api/v1/";

    protected static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    protected readonly HttpClient _client;
    protected readonly ITestOutputHelper _outputHelper;
    protected readonly CustomWebApplicationFactory _factory;

    protected IntegrationTestBase(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
    {
        _outputHelper = outputHelper;
        _factory = factory;
        _client = factory.CreateClient();
    }

    protected record PagedResponse<T>(List<T> Items, int TotalItems, int TotalPages, int PageNumber, int PageSize, bool IsLastPage);

    protected record ListResponse<T>(List<T> Items);

    protected async Task<T> ReadOk<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<T>(JsonOptions);
        Assert.NotNull(body);
        return body!;
    }
}
