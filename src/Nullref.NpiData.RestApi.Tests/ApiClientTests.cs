using System.Reflection;
using Nullref.NpiData.MockData;
using Client = Nullref.NpiData.ApiClient;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>Round-trips the generated <c>Nullref.NpiData.ApiClient</c> against the in-memory API.</summary>
public class ApiClientTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly Client.NpiDataClient _npi;

    public ApiClientTests(CustomWebApplicationFactory factory)
    {
        _npi = new Client.NpiDataClient("http://localhost", factory.CreateClient());
    }

    [Fact]
    public async Task ProviderGet_ByNpi_ReturnsTheRecord()
    {
        var provider = await _npi.Provider.ProviderGetAsync(MockNpis.SmithJane);

        Assert.Equal(MockNpis.SmithJane, provider.Npi);
        Assert.Equal("SMITH", provider.LastName);
        Assert.True(provider.IsActive);
        Assert.NotEmpty(provider.Taxonomies);
    }

    [Fact]
    public async Task ProviderGet_Search_BindsEveryRequiredParameterAndPages()
    {
        var page = await _npi.Provider.ProviderGetAsync(
            npiFilter: null, lastName: "Smith", firstName: null, organizationName: null, entityTypeFilter: null,
            credentialFilter: null, sexFilter: null, stateFilter: null, city: null, postalCode: null, nearPostalCode: null, radiusMiles: null,
            addressType: Client.ProviderSearchAddressConstants.PracticeLocation, phone: null, taxonomyFilter: null,
            primaryTaxonomyOnly: false, specialty: null, licenseStateCode: null, licenseNumber: null,
            status: Client.ProviderStatusFilterConstants.Active, performsHcpcsFilter: null, prescribesInPartD: null, inShortageCountyFilter: null, inUnderservedCounty: null, medicareEnrolled: null, medicareOptedOut: null, isOpioidTreatmentProgram: null, medicareEnrollmentPending: null, canOrderAndRefer: null, exclusionStatus: Client.ExclusionFilterConstants.Any, enumerationDateFrom: null, enumerationDateTo: null,
            lastUpdateDateFrom: null, lastUpdateDateTo: null, includeOtherNames: false, includeSecondaryLocations: true, reassignsToNpi: null, medicareSpecialtyFilter: null, minLicenseStateCount: null, outOfStateLicenseWithinDays: null, minBillingOrganizationCount: null, maxGroupSize: null, minMedicareVolumePercentile: null, practiceAddressChangedWithinDays: null, endpointTypeFilter: null, authorizedOfficialLastName: null,
            graduationYearFrom: null, graduationYearTo: null, medicalSchool: null, facilityCcnFilter: null, countyFipsFilter: null, groupPacId: null, offersTelehealth: null, acceptsMedicareAssignment: null,
            pageNumber: 1, pageSize: 25, order: null, search: null);

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, x => Assert.StartsWith("SMITH", x.LastName));
        Assert.Equal(1, page.PageNumber);
    }

    [Fact]
    public async Task ProviderGet_DateFilter_SerializesNodaTimeDates()
    {
        var page = await _npi.Provider.ProviderGetAsync(
            null, "Smith", null, null, null, null, null, null, null, null, null, null,
            Client.ProviderSearchAddressConstants.PracticeLocation, null, null, false, null, null, null,
            Client.ProviderStatusFilterConstants.All, null, null, null, null, null, null, null, null, null, Client.ExclusionFilterConstants.Any, new NodaTime.LocalDate(2001, 1, 1), new NodaTime.LocalDate(2026, 1, 1),
            null, null, false, true, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, 1, 25, null, null);

        Assert.NotEmpty(page.Items);
    }

    [Fact]
    public async Task ProviderGet_InvalidDate_ThrowsTypedApiExceptionWithFieldErrors()
    {
        var ex = await Assert.ThrowsAsync<Client.ApiException<Client.UnprocessableEntityResponseModel>>(() => _npi.Provider.ProviderGetAsync(
            null, "Smith", null, null, null, null, null, null, null, null, null, null,
            Client.ProviderSearchAddressConstants.PracticeLocation, null, null, false, null, null, null,
            Client.ProviderStatusFilterConstants.All, null, null, null, null, null, null, null, null, null, Client.ExclusionFilterConstants.Any, new NodaTime.LocalDate(1990, 1, 1), null,
            null, null, false, true, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, 1, 25, null, null));

        Assert.Equal(422, ex.StatusCode);
        Assert.Contains("enumerationDateFrom", ex.Result.Errors.Keys);
    }

    [Fact]
    public async Task Verify_MatchAndMismatch()
    {
        var match = await _npi.Provider.VerifyAsync(new Client.ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "smith" });
        var mismatch = await _npi.Provider.VerifyAsync(new Client.ProviderVerifyModel { Npi = MockNpis.SmithJane, LastName = "Jones" });

        Assert.True(match.IsMatch);
        Assert.False(mismatch.IsMatch);
    }

    [Fact]
    public async Task Batch_ReturnsOnlyKnownNpis()
    {
        var result = await _npi.Provider.BatchAsync([MockNpis.SmithJane, MockNpis.LeeSam]);

        Assert.Equal(2, result.Items.Count);
    }

    [Fact]
    public async Task ImportRun_Latest_ReturnsASucceededRun()
    {
        var run = await _npi.ImportRun.LatestAsync();

        Assert.Equal(Client.ImportRunStatusConstants.Succeeded, run.Status);
    }

    [Fact]
    public async Task Taxonomy_Search_ReturnsPagedItems()
    {
        var page = await _npi.Taxonomy.TaxonomyAsync(null, 1, 10, null, "family");

        Assert.NotEmpty(page.Items);
    }

    [Fact]
    public async Task ProviderGet_UnknownNpi_ThrowsApiException404()
    {
        var ex = await Assert.ThrowsAnyAsync<Client.ApiException>(() => _npi.Provider.ProviderGetAsync("1234567893"));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task ProviderGet_SearchWithoutCriterion_ListsEveryActiveProvider()
    {
        var page = await _npi.Provider.ProviderGetAsync(
            null, null, null, null, null, null, null, null, null, null, null, null,
            Client.ProviderSearchAddressConstants.PracticeLocation, null, null, false, null, null, null,
            Client.ProviderStatusFilterConstants.Active, null, null, null, null, null, null, null, null, null, Client.ExclusionFilterConstants.Any, null, null, null, null, false, true, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, 1, 25, null, null);

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, x => Assert.True(x.IsActive));
    }

    [Fact]
    public async Task Facility_FindAndSearch_RoundTrip()
    {
        var facility = await _npi.Facility.FacilityGetAsync(MockEnrichment.PeachtreeGeneralCcn);
        var page = await _npi.Facility.FacilityGetAsync(null, null, null, null, 1, 10, null, "peachtree");
        var shared = await _npi.Facility.FacilityGetAsync(null, null, null, MockEnrichment.SharedOwnerPacId, 1, 10, null, null);

        Assert.Equal(3, facility.AffiliatedProviderCount);
        Assert.Equal(Client.FacilityTypeConstants.Hospital, facility.FacilityType);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(page.Items).Ccn);
        Assert.Equal(2, shared.TotalItems);
        Assert.Equal(4, facility.Enrollment!.Owners.Count);
    }

    [Fact]
    public async Task ProviderGet_ByNpi_CarriesTheEnrichmentSections()
    {
        var provider = await _npi.Provider.ProviderGetAsync(MockNpis.SmithJane);

        Assert.Equal(2005, provider.Training.GraduationYear);
        Assert.Equal(2, provider.Groups.Count);
        Assert.Equal(2, provider.Facilities.Count);
        Assert.Equal(Client.MedicareAssignmentConstants.Yes, provider.AcceptsMedicareAssignment);
    }

    [Fact]
    public void Facade_ExposesOneClientPerApiArea()
    {
        // Every generated client must be reachable from the facade, so a new API area cannot ship without one.
        var generated = GeneratedClients().Select(t => t.Name).OrderBy(x => x).ToList();
        var exposed = typeof(Client.NpiDataClient).GetProperties()
            .Where(p => p.PropertyType.Name.StartsWith("I") && p.PropertyType.Name.EndsWith("Client"))
            .Select(p => p.PropertyType.Name[1..])
            .OrderBy(x => x)
            .ToList();

        Assert.Equal(generated, exposed);
        Assert.IsAssignableFrom<Client.IFacilityClient>(_npi.Facility);
        Assert.IsAssignableFrom<Client.IProviderClient>(_npi.Provider);
        Assert.IsAssignableFrom<Client.IMarketClient>(_npi.Market);
        Assert.IsAssignableFrom<Client.IStaffingClient>(_npi.Staffing);
    }

    /// <summary>
    /// A client without the NodaTime serializer settings fails the first response that carries a date
    /// (the market and staffing briefs all do), and only against the real API. This catches it here.
    /// </summary>
    [Fact]
    public void GeneratedClients_AllConfigureNodaTimeSerialization()
    {
        var withoutNodaTime = new List<string>();
        foreach (var type in GeneratedClients())
        {
            var client = Activator.CreateInstance(type, "http://localhost", new HttpClient())!;
            var settings = (System.Text.Json.JsonSerializerOptions)type
                .GetProperty("JsonSerializerSettings", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(client)!;

            // A LocalDateTime only round-trips when the NodaTime converters are registered.
            try { System.Text.Json.JsonSerializer.Deserialize<NodaTime.LocalDateTime>("\"2026-10-29T14:03:51.728002\"", settings); }
            catch (System.Text.Json.JsonException) { withoutNodaTime.Add(type.Name); }
        }

        Assert.True(withoutNodaTime.Count == 0, "Add a partial class with ConfigureForNodaTime in ClientBase.cs for: " + string.Join(", ", withoutNodaTime));
    }

    private static List<Type> GeneratedClients()
        => typeof(Client.ClientBase).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Client") && t.Namespace == "Nullref.NpiData.ApiClient" && t.GetInterfaces().Any(i => i.Name == "I" + t.Name))
            .ToList();

    [Fact]
    public void GeneratedClients_AllDeriveFromClientBase()
    {
        var clients = typeof(Client.ClientBase).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Client") && t.Namespace == "Nullref.NpiData.ApiClient" && t.GetInterfaces().Any(i => i.Name == "I" + t.Name))
            .ToList();

        Assert.True(clients.Count >= 3);
        Assert.All(clients, t => Assert.True(t.IsSubclassOf(typeof(Client.ClientBase)), $"{t.Name} must derive from ClientBase"));
    }

    [Fact]
    public void ApiClient_ReferencesNoSolutionAssemblies()
    {
        var references = typeof(Client.ClientBase).Assembly.GetReferencedAssemblies().Select(a => a.Name!);

        Assert.DoesNotContain(references, n => n.StartsWith("Nullref.NpiData", StringComparison.Ordinal));
    }
}
