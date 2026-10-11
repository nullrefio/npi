using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class MedicalEquipmentSupplierControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{MedicalEquipmentSupplierController.ControllerMainPath}";

    private record SupplierDto(string SupplierId, string BusinessName, string? State, bool? AcceptsAssignment, List<string>? Categories);

    private record CategoryDto(string Category, int SupplierCount);

    private record ItemsDto(List<CategoryDto> Items);

    [Fact]
    public async Task Get_ReturnsPageOrderedByName()
    {
        var page = await ReadOk<PagedResponse<SupplierDto>>(await _client.GetAsync(DomainPath));

        Assert.Equal(3, page.TotalItems);
        Assert.Equal("DECATUR ORTHOTICS", page.Items.First().BusinessName);
    }

    [Fact]
    public async Task Get_SearchAndRepeatedFilterKeys_Bind()
    {
        var page = await ReadOk<PagedResponse<SupplierDto>>(await _client.GetAsync($"{DomainPath}?stateFilter=GA&stateFilter=TX&categoryFilter=Canes%20and%2For%20Crutches&categoryFilter=Oxygen%20Equipment%20and%2For%20Supplies&acceptsAssignment=true"));

        Assert.Equal("34300001", Assert.Single(page.Items).SupplierId);
    }

    [Fact]
    public async Task GetSupplier_ReturnsTheLocationWithCategories()
    {
        var supplier = await ReadOk<SupplierDto>(await _client.GetAsync($"{DomainPath}/34300001"));

        Assert.Equal(["Canes and/or Crutches", "Oxygen Equipment and/or Supplies"], supplier.Categories);
    }

    [Fact]
    public async Task GetSupplier_Unknown_Returns404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/99999999")).StatusCode);

    [Theory]
    [InlineData("abc")]
    [InlineData("1234567890123")]
    public async Task GetSupplier_MalformedId_Returns404(string id)
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{id}")).StatusCode);

    [Fact]
    public async Task GetCategory_ListsKindsWithCounts()
    {
        var categories = (await ReadOk<ItemsDto>(await _client.GetAsync($"{DomainPath}/category"))).Items;

        Assert.Equal(3, categories.Count);
        Assert.Equal(2, categories.Single(x => x.Category == "Canes and/or Crutches").SupplierCount);
    }

    [Theory]
    [InlineData("pageSize=101")]
    [InlineData("zip5Filter=3030")]
    [InlineData("stateFilter=Georgia")]
    public async Task Get_BadQuery_Returns422(string query)
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?{query}")).StatusCode);
}
