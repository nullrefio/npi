using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>
/// Integration tests for <see cref="ProviderController"/>. Every search dimension binds from a plain query string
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

    [Fact]
    public async Task Get_EnrichmentFilters_BindFromAPlainQueryString()
    {
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await SearchNpis("medicalSchool=emory&graduationYearFrom=1990&graduationYearTo=2010"));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.SmithJohn, MockNpis.PatelAnilMd), await SearchNpis($"facilityCcnFilter={MockEnrichment.PeachtreeGeneralCcn}"));
        Assert.Equal(Npis(MockNpis.PatelAnilMd, MockNpis.OkaforChidiRecent, MockNpis.SmithJane), await SearchNpis($"facilityCcnFilter={MockEnrichment.HoustonRehabCcn}&facilityCcnFilter={MockEnrichment.DecaturLtacCcn}"));
        Assert.Equal(Npis(MockNpis.SmithJane), await SearchNpis($"groupPacId={MockEnrichment.DecaturGroupPacId}&offersTelehealth=true"));
        Assert.Equal(Npis(MockNpis.SmithJane, MockNpis.PatelAnilMd), await SearchNpis("acceptsMedicareAssignment=true"));
    }

    private record DistanceRowDto(string Npi, double? DistanceMiles);

    [Fact]
    public async Task Get_NearPostalCode_ReturnsDistancesNearestFirst()
    {
        var page = await ReadOk<PagedResponse<DistanceRowDto>>(await _client.GetAsync($"{DomainPath}?nearPostalCode=30303&radiusMiles=25&status=All&pageSize=100"));

        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithJohn && x.DistanceMiles == 0);
        Assert.Contains(page.Items, x => x.Npi == MockNpis.SmithJane && x.DistanceMiles > 5);
        Assert.DoesNotContain(page.Items, x => x.Npi == MockNpis.JonesMaria);
        Assert.Equal(page.Items.Select(x => x.DistanceMiles).Order().ToList(), page.Items.Select(x => x.DistanceMiles).ToList());
    }

    [Fact]
    public async Task Get_NearPostalCode_BadInput_Returns422()
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?nearPostalCode=303")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?nearPostalCode=30303&radiusMiles=101")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?radiusMiles=10")).StatusCode);
    }

    [Fact]
    public async Task Get_NearUnknownZip_Returns422OnTheField()
    {
        var response = await _client.GetAsync($"{DomainPath}?nearPostalCode=00001");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("nearPostalCode", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_NearZipWhileTheGatewayIsDown_Returns503WithAMessage()
    {
        _factory.Geolocation.Down = true;
        try
        {
            var response = await _client.GetAsync($"{DomainPath}?nearPostalCode=00002");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal("60", response.Headers.RetryAfter?.Delta?.TotalSeconds.ToString());
            Assert.Contains("\"errorMessage\":\"The location service is not available right now", body);
            Assert.Contains("\"status\":503", body);

            // a ZIP already cached still works while the gateway is down
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}?nearPostalCode=30303")).StatusCode);
        }
        finally
        {
            _factory.Geolocation.Down = false;
        }
    }

    [Fact]
    public async Task Get_BadEnrichmentFilters_Return422()
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?facilityCcnFilter=123")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?graduationYearFrom=2020&graduationYearTo=2010")).StatusCode);
    }

    [Fact]
    public async Task GetProvider_ReturnsTheEnrichmentSections()
    {
        var raw = await (await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}")).Content.ReadAsStringAsync();

        Assert.Contains("\"medicalSchool\":\"EMORY UNIVERSITY SCHOOL OF MEDICINE\"", raw);
        Assert.Contains("\"acceptsMedicareAssignment\":\"Yes\"", raw);
        Assert.Contains("\"facilityName\":\"PEACHTREE GENERAL HOSPITAL\"", raw);
    }

    [Fact]
    public async Task GetProvider_WithoutCmsRecord_HasNullTrainingAndEmptyLists()
    {
        var raw = await (await _client.GetAsync($"{DomainPath}/{MockNpis.LeeSam}")).Content.ReadAsStringAsync();

        Assert.Contains("\"training\":null", raw);
        Assert.Contains("\"groups\":[]", raw);
        Assert.Contains("\"facilities\":[]", raw);
    }

    [Fact]
    public async Task Get_Search_ReturnsOk()
    {
        var response = await _client.GetAsync($"{DomainPath}?lastName=smith");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetProvider_ReturnsOk()
    {
        var response = await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetBatch_ReturnsOk()
    {
        var response = await _client.GetAsync($"{DomainPath}/{ProviderController.BatchPath}?npiFilter={MockNpis.SmithJane}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ExecuteVerify_ReturnsOk()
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
        { "stateFilter=WA&stateFilter=OR&includeSecondaryLocations=false", [MockNpis.TaylorAlex, MockNpis.LeeSam, MockNpis.BakerDanaReactivated] },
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
        { "reassignsToNpi=" + MockNpis.GeneralHospital, [MockNpis.SmithJane, MockNpis.PatelAnilMd] },
        { "medicareSpecialtyFilter=14-11&medicareSpecialtyFilter=99-99", [MockNpis.SmithJane, MockNpis.PatelAnilMd] },
        { "medicareSpecialtyFilter=14-08", [MockNpis.SmithJane] },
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
    public async Task Get_NoCriterion_ReturnsTheFirstPageOfActiveProviders()
    {
        var page = await ReadOk<PagedResponse<ProviderRowDto>>(await _client.GetAsync(DomainPath));

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, x => Assert.True(x.IsActive));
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

    private record ChangeFeedDto(List<ChangeDto> Items, long NextAfterSequence, bool HasMore);
    private record ChangeDto(long Sequence, string Npi, string ChangeType, string Summary);

    [Fact]
    public async Task GetWeeklyChanges_WithoutCredentials_ReturnsAnEmptyChartWhenNothingWasDetected()
        => Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/changes/weekly")).StatusCode);

    [Fact]
    public async Task GetChanges_NoChangesYet_IsAnEmptyFeedThatKeepsTheCursor()
    {
        var feed = await ReadOk<ChangeFeedDto>(await _client.GetAsync($"{DomainPath}/{ProviderController.ChangesPath}?afterSequence=7&limit=10&changeTypeFilter=Deactivated&stateFilter=GA"));

        Assert.Empty(feed.Items);
        Assert.Equal(7, feed.NextAfterSequence);
        Assert.False(feed.HasMore);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=1001")]
    [InlineData("afterSequence=-1")]
    [InlineData("stateFilter=Georgia")]
    [InlineData("changeTypeFilter=Unknown")]
    public async Task GetChanges_BadInput_Returns422(string query)
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/{ProviderController.ChangesPath}?{query}")).StatusCode);

    [Fact]
    public async Task ExecuteChangesQuery_WithoutCredentials_ReturnsAFeed()
    {
        var response = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.ChangesQueryPath}", new { npis = new[] { MockNpis.SmithJane }, afterSequence = 0, limit = 50 });

        var feed = await ReadOk<ChangeFeedDto>(response);
        Assert.Empty(feed.Items);
    }

    [Fact]
    public async Task ExecuteChangesQuery_BadBody_Returns422()
    {
        var empty = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.ChangesQueryPath}", new { npis = Array.Empty<string>() });
        var badNpi = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.ChangesQueryPath}", new { npis = new[] { "1234567890" } });
        var tooMany = await _client.PostAsJsonAsync($"{DomainPath}/{ProviderController.ChangesQueryPath}", new { npis = Enumerable.Repeat(MockNpis.SmithJane, 5001).ToArray() });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, empty.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badNpi.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMany.StatusCode);
    }

    [Fact]
    public async Task GetHistory_ReturnsAPageAndRejectsABadNpi()
    {
        var page = await ReadOk<PagedResponse<ChangeDto>>(await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}/history"));
        Assert.Empty(page.Items);
        Assert.Equal(25, page.PageSize);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/1234567890/history")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}/history?pageSize=101")).StatusCode);
    }
}
