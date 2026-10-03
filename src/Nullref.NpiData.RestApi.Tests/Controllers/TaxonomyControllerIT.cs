using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class TaxonomyControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{TaxonomyController.ControllerMainPath}";

    private record TaxonomyDto(string Code, string Classification, string? Specialization, string DisplayName, string? Section);

    [Fact]
    public async Task Get_AnonymousRequest_Succeeds()
    {
        var page = await ReadOk<PagedResponse<TaxonomyDto>>(await _client.GetAsync(DomainPath));

        Assert.Equal(14, page.TotalItems);
    }

    [Fact]
    public async Task Get_Search_FindsTheCodeBySpecializationText()
    {
        var page = await ReadOk<PagedResponse<TaxonomyDto>>(await _client.GetAsync($"{DomainPath}?search=cardio"));

        Assert.Equal("207RC0000X", Assert.Single(page.Items).Code);
    }

    [Fact]
    public async Task Get_SectionFilter_ReturnsOnlyThatSection()
    {
        var page = await ReadOk<PagedResponse<TaxonomyDto>>(await _client.GetAsync($"{DomainPath}?section=Non-Individual"));

        Assert.Equal(3, page.TotalItems);
        Assert.All(page.Items, x => Assert.Equal("Non-Individual", x.Section));
    }

    [Fact]
    public async Task Get_SortedByClassificationDescending_IsOrdered()
    {
        var page = await ReadOk<PagedResponse<TaxonomyDto>>(await _client.GetAsync($"{DomainPath}?pageSize=100&order=Classification,Desc"));

        Assert.Equal(page.Items.Select(x => x.Classification).OrderByDescending(x => x, StringComparer.Ordinal).ToList(), page.Items.Select(x => x.Classification).ToList());
    }

    [Fact]
    public async Task Get_PageSizeAboveTheMaximum_Returns422()
    {
        var response = await _client.GetAsync($"{DomainPath}?pageSize=101");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }
}
