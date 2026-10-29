using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class FacilityControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{FacilityController.ControllerMainPath}";

    private record FacilityDto(string Ccn, string Name, string FacilityType, string? State, int? OverallStarRating, int AffiliatedProviderCount);

    [Fact]
    public async Task ClinicianSpecialties_AreAnonymous_AndABadCcnIs404()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/{MockEnrichment.PeachtreeGeneralCcn}/clinician-specialties")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/12/clinician-specialties")).StatusCode);
    }

    [Fact]
    public async Task Get_ReturnsPageOrderedByName()
    {
        var page = await ReadOk<PagedResponse<FacilityDto>>(await _client.GetAsync(DomainPath));

        Assert.Equal(3, page.TotalItems);
        Assert.Equal("DECATUR LONG TERM ACUTE CARE", page.Items.First().Name);
    }

    [Fact]
    public async Task Get_SearchAndRepeatedFilterKeys_Bind()
    {
        var page = await ReadOk<PagedResponse<FacilityDto>>(await _client.GetAsync($"{DomainPath}?search=hospital&stateFilter=GA&stateFilter=TX&facilityTypeFilter=Hospital"));

        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(page.Items).Ccn);
    }

    [Fact]
    public async Task Get_EnumsAreWrittenAsNames()
    {
        var raw = await (await _client.GetAsync(DomainPath)).Content.ReadAsStringAsync();

        Assert.Contains("\"facilityType\":\"LongTermCare\"", raw);
    }

    [Fact]
    public async Task GetFacility_ReturnsTheFacilityWithItsProviderCount()
    {
        var facility = await ReadOk<FacilityDto>(await _client.GetAsync($"{DomainPath}/{MockEnrichment.PeachtreeGeneralCcn}"));

        Assert.Equal(4, facility.OverallStarRating);
        Assert.Equal(3, facility.AffiliatedProviderCount);
    }

    [Fact]
    public async Task GetFacility_Unknown_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{MockEnrichment.UnlistedCcn}")).StatusCode);
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("1234567")]
    [InlineData("12-456")]
    public async Task GetFacility_MalformedCcn_Returns404(string ccn)
    {
        // the route constraint does not match, so the request never reaches the action
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{ccn}")).StatusCode);
    }

    [Fact]
    public async Task GetFacility_LowercaseCcn_IsAccepted()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{DomainPath}/{MockEnrichment.PeachtreeGeneralCcn.ToLowerInvariant()}")).StatusCode);
    }

    [Fact]
    public async Task Get_PageSizeAboveTheMaximum_Returns422()
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?pageSize=101")).StatusCode);
    }

    private record Program340BDto(string Entity340BId, bool IsActive);

    private record Facility340BDto(string Ccn, Program340BDto? Program340B);

    [Fact]
    public async Task Get_Is340B_FiltersAndTheFacilityShowsItsProgram()
    {
        var page = await ReadOk<PagedResponse<FacilityDto>>(await _client.GetAsync($"{DomainPath}?is340B=true"));
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(page.Items).Ccn);

        var facility = await ReadOk<Facility340BDto>(await _client.GetAsync($"{DomainPath}/{MockEnrichment.PeachtreeGeneralCcn}"));
        Assert.True(facility.Program340B!.IsActive);
        Assert.Null((await ReadOk<Facility340BDto>(await _client.GetAsync($"{DomainPath}/{MockEnrichment.DecaturLtacCcn}"))).Program340B);
    }

    private record OwnerDto(string OwnerPacId, string OwnerType, string? OwnerName, string Role, decimal? OwnershipPercent, bool? IsPrivateEquity, int OtherEnrollmentCount);

    private record EnrollmentDto(string EnrollmentId, string Npi, bool HasProviderProfile, List<OwnerDto> Owners);

    private record FacilityEnrollmentDto(string Ccn, EnrollmentDto? Enrollment);

    [Fact]
    public async Task GetFacility_ShowsTheEnrollmentAndItsOwners_WithoutAddresses()
    {
        var raw = await (await _client.GetAsync($"{DomainPath}/{MockEnrichment.PeachtreeGeneralCcn}")).Content.ReadAsStringAsync();
        var facility = System.Text.Json.JsonSerializer.Deserialize<FacilityEnrollmentDto>(raw, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        Assert.True(facility.Enrollment!.HasProviderProfile);
        Assert.Equal(4, facility.Enrollment.Owners.Count);
        var holding = facility.Enrollment.Owners[0];
        Assert.Equal("Organization", holding.OwnerType);
        Assert.Equal(60m, holding.OwnershipPercent);
        Assert.Equal(1, holding.OtherEnrollmentCount);
        Assert.Contains("\"ownerPacId\":\"0100000001\"", raw);
        Assert.DoesNotContain("address", raw.Replace("addressLine1", string.Empty, StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
        Assert.Null((await ReadOk<FacilityEnrollmentDto>(await _client.GetAsync($"{DomainPath}/{MockEnrichment.HoustonRehabCcn}"))).Enrollment);
    }

    [Fact]
    public async Task Get_OwnerPacId_BindsAndFilters_AndABadOneIs422()
    {
        var page = await ReadOk<PagedResponse<FacilityDto>>(await _client.GetAsync($"{DomainPath}?ownerPacId={MockEnrichment.SharedOwnerPacId}"));
        Assert.Equal(2, page.TotalItems);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{DomainPath}?ownerPacId=abc")).StatusCode);
    }
}
