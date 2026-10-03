using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>
/// Integration tests for <see cref="ProviderController"/>. There are no 401 tests: nothing is protected. Instead
/// the suite proves an anonymous request succeeds, and that every search dimension binds from a plain query string
/// (repeated keys for lists, ISO dates for the date ranges, enum names for enums).
/// </summary>
public class ProviderControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{ProviderController.ControllerMainPath}";

    private record ProviderRowDto(string Npi, string DisplayName, string EntityType, bool IsActive, string? PrimaryTaxonomy);
    private record TaxonomyDto(int Slot, string TaxonomyCode, bool IsPrimary, string? DisplayName);
    private record ProviderDto(string Npi, string EntityType, string? LastName, bool IsActive, string? PrimaryTaxonomy, List<TaxonomyDto> Taxonomies, string? DeactivationDate);
    private record VerifyDto(bool IsMatch);

    private async Task<List<string>> SearchNpis(string query)
    {
        var page = await ReadOk<PagedResponse<ProviderRowDto>>(await _client.GetAsync($"{DomainPath}?{query}"));
        return page.Items.Select(x => x.Npi).OrderBy(x => x).ToList();
    }

    private static List<string> Npis(params string[] npis) => npis.OrderBy(x => x).ToList();

    // ---- anonymous access ----

    [Fact]
    public async Task Get_AnonymousRequest_Succeeds()
    {
        var response = await _client.GetAsync($"{DomainPath}?lastName=smith");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Headers.WwwAuthenticate);
        Assert.Null(_client.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public async Task GetProvider_AnonymousRequest_Succeeds()
    {
        var response = await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetBatch_AnonymousRequest_Succeeds()
    {
        var response = await _client.GetAsync($"{DomainPath}/{ProviderController.BatchPath}?npiFilter={MockNpis.SmithJane}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteVerify_AnonymousRequest_Succeeds()
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.VerifyPath}", new { npi = MockNpis.SmithJane, lastName = "Smith" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Get_AnyResponse_IsNotCached()
    {
        var response = await _client.GetAsync($"{DomainPath}?lastName=smith");

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    // ---- query string binding, one case per search dimension ----

    public static TheoryData<string, string[]> Dimensions => new()
    {
        { "search=smith%20jane", [MockNpis.SmithJane] },
        { $"search={MockNpis.PatelAnilMd}", [MockNpis.PatelAnilMd] },
        { $"npiFilter={MockNpis.SmithJane}&npiFilter={MockNpis.LeeSam}", [MockNpis.SmithJane, MockNpis.LeeSam] },
        { "lastName=smithers", [MockNpis.SmithersAlan] },
        { "firstName=mar", [MockNpis.JonesMaria, MockNpis.RossiMarcoNeurology] },
        { "organizationName=pharmacy", [MockNpis.MainStreetPharmacy] },
        { "entityTypeFilter=Organization", [MockNpis.AcmePrimaryCare, MockNpis.GeneralHospital, MockNpis.MainStreetPharmacy] },
        { "credentialFilter=D.O.", [MockNpis.SmithJohn] },
        { "sexFilter=NotSpecified", [MockNpis.TaylorAlex] },
        { "stateFilter=WA&stateFilter=OR", [MockNpis.TaylorAlex, MockNpis.LeeSam, MockNpis.BakerDanaReactivated] },
        { "city=houston&firstName=gr", [MockNpis.KimGraceCardio] },
        { "postalCode=30342", [MockNpis.SmithJane, MockNpis.PatelAnilMd] },
        { "city=marietta&addressType=Mailing", [MockNpis.GeneralHospital] },
        { "city=boulder&addressType=Any", [MockNpis.DavisPriyaTwoAddresses] },
        { "phone=(404)%20555-0101", [MockNpis.SmithJane] },
        { "taxonomyFilter=207RC0000X&taxonomyFilter=2084N0400X", [MockNpis.SmithJohn, MockNpis.KimGraceCardio, MockNpis.RossiMarcoNeurology] },
        { "taxonomyFilter=208000000X&primaryTaxonomyOnly=true", [MockNpis.GarciaLuisThreeTaxonomies, MockNpis.KimDanielPeds] },
        { "specialty=cardio", [MockNpis.SmithJohn, MockNpis.KimGraceCardio] },
        { "licenseStateCode=GA&licenseNumber=99001", [MockNpis.RossiMarcoNeurology] },
        { "stateFilter=AZ&status=Deactivated", [MockNpis.AdamsCarlDeactivated] },
        { "stateFilter=AZ&stateFilter=OR&status=All", [MockNpis.AdamsCarlDeactivated, MockNpis.BakerDanaReactivated] },
        { "enumerationDateFrom=2024-03-15&enumerationDateTo=2024-03-15", [MockNpis.OkaforChidiRecent] },
        { "lastUpdateDateFrom=2026-04-01", [MockNpis.OkaforChidiRecent] },
        { "lastName=willis&includeOtherNames=true", [MockNpis.WilliamsBrownAnn] },
        { "authorizedOfficialLastName=jones", [MockNpis.AcmePrimaryCare] },
    };

    [Theory]
    [MemberData(nameof(Dimensions))]
    public async Task Get_SearchDimensionFromQueryString_FiltersAsExpected(string query, string[] expected)
    {
        var found = await SearchNpis(query);

        Assert.Equal(Npis(expected), found);
    }

    [Fact]
    public async Task Get_StatusNotGiven_ReturnsOnlyActiveProviders()
    {
        var found = await SearchNpis("stateFilter=AZ&stateFilter=OR");

        Assert.Equal(Npis(MockNpis.BakerDanaReactivated), found);
    }

    // ---- paging and sorting ----

    [Fact]
    public async Task Get_PagedAndSorted_ReturnsPageMetadata()
    {
        var page = await ReadOk<PagedResponse<ProviderRowDto>>(await _client.GetAsync($"{DomainPath}?entityTypeFilter=Individual&pageSize=8&pageNumber=3&order=LastName,Desc"));

        Assert.Equal(20, page.TotalItems);
        Assert.Equal(3, page.TotalPages);
        Assert.Equal(4, page.Items.Count);
        Assert.True(page.IsLastPage);
        Assert.Equal(8, page.PageSize);
    }

    [Fact]
    public async Task Get_EnumsAreWrittenAsNames()
    {
        var response = await _client.GetAsync($"{DomainPath}?search={MockNpis.GeneralHospital}");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Contains("\"entityType\":\"Organization\"", raw);
    }

    [Fact]
    public async Task Get_PageSizeAboveTheMaximum_Returns422()
    {
        var response = await _client.GetAsync($"{DomainPath}?lastName=smith&pageSize=101");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Get_PastTheResultWindow_Returns422()
    {
        var response = await _client.GetAsync($"{DomainPath}?lastName=smith&pageSize=100&pageNumber=101");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    // ---- validation ----

    [Fact]
    public async Task Get_NoCriterion_Returns422WithFieldErrors()
    {
        var response = await _client.GetAsync(DomainPath);
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("Enter a name, NPI, location or specialty", raw);
    }

    [Theory]
    [InlineData("stateFilter=Georgia")]
    [InlineData("npiFilter=123")]
    [InlineData("taxonomyFilter=207Q")]
    [InlineData("postalCode=1234")]
    [InlineData("phone=555")]
    [InlineData("licenseNumber=12345")]
    [InlineData("enumerationDateFrom=2024-02-01&enumerationDateTo=2024-01-01")]
    public async Task Get_InvalidFilter_Returns422(string query)
    {
        var response = await _client.GetAsync($"{DomainPath}?{query}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownEnumName_Returns422BeforeTheService()
    {
        var response = await _client.GetAsync($"{DomainPath}?sexFilter=Banana");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    // ---- find ----

    [Fact]
    public async Task GetProvider_Known_ReturnsTheFullRecord()
    {
        var provider = await ReadOk<ProviderDto>(await _client.GetAsync($"{DomainPath}/{MockNpis.GarciaLuisThreeTaxonomies}"));

        Assert.Equal(MockNpis.GarciaLuisThreeTaxonomies, provider.Npi);
        Assert.Equal("Individual", provider.EntityType);
        Assert.Equal(3, provider.Taxonomies.Count);
        Assert.Equal(2, Assert.Single(provider.Taxonomies, x => x.IsPrimary).Slot);
    }

    [Fact]
    public async Task GetProvider_Deactivated_IsReturnedWithItsDate()
    {
        var provider = await ReadOk<ProviderDto>(await _client.GetAsync($"{DomainPath}/{MockNpis.AdamsCarlDeactivated}"));

        Assert.False(provider.IsActive);
        Assert.StartsWith("2020-06-30", provider.DeactivationDate);
    }

    [Fact]
    public async Task GetProvider_UnknownButValidNpi_Returns404()
    {
        var response = await _client.GetAsync($"{DomainPath}/1234567893");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProvider_BadCheckDigit_Returns422()
    {
        var response = await _client.GetAsync($"{DomainPath}/1234567890");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("abcdefghij")]
    [InlineData("12345678901")]
    public async Task GetProvider_NotTenDigits_DoesNotMatchTheRoute(string npi)
    {
        var response = await _client.GetAsync($"{DomainPath}/{npi}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---- batch ----

    [Fact]
    public async Task GetBatch_RepeatedKeys_ReturnsThoseProvidersOrderedByNpi()
    {
        var result = await ReadOk<ListResponse<ProviderDto>>(await _client.GetAsync(
            $"{DomainPath}/{ProviderController.BatchPath}?npiFilter={MockNpis.LeeSam}&npiFilter={MockNpis.SmithJane}&npiFilter=1234567893"));

        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.LeeSam), result.Items.Select(x => x.Npi).ToList());
    }

    [Fact]
    public async Task GetBatch_NoNpi_Returns422()
    {
        var response = await _client.GetAsync($"{DomainPath}/{ProviderController.BatchPath}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task GetBatch_MoreThan100_Returns422()
    {
        var keys = string.Join("&", Enumerable.Range(1, 101).Select(i => $"npiFilter={NpiValidatorFor(i)}"));

        var response = await _client.GetAsync($"{DomainPath}/{ProviderController.BatchPath}?{keys}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    private static string NpiValidatorFor(int i) => Nullref.NpiData.Infrastructure.NpiValidator.Complete($"300{i:000000}");

    // ---- verify ----

    [Theory]
    [InlineData("Smith", true)]
    [InlineData("SMITH", true)]
    [InlineData("Jones", false)]
    public async Task ExecuteVerify_LastName_MatchesCaseInsensitively(string lastName, bool expected)
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.VerifyPath}", new { npi = MockNpis.SmithJane, lastName });

        Assert.Equal(expected, (await ReadOk<VerifyDto>(response)).IsMatch);
    }

    [Fact]
    public async Task ExecuteVerify_DeactivatedProvider_DoesNotMatch()
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.VerifyPath}", new { npi = MockNpis.AdamsCarlDeactivated, lastName = "Adams" });

        Assert.False((await ReadOk<VerifyDto>(response)).IsMatch);
    }

    [Fact]
    public async Task ExecuteVerify_BadNpi_Returns422()
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.VerifyPath}", new { npi = "1234567890", lastName = "Smith" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteVerify_BlankLastName_Returns422()
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.VerifyPath}", new { npi = MockNpis.SmithJane, lastName = " " });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteVerify_Get_IsNotAllowed()
    {
        var response = await _client.GetAsync($"{DomainPath}/{ProviderController.VerifyPath}");

        Assert.True(response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound);
    }
}
