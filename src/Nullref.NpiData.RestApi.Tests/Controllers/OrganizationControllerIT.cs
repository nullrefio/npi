using Microsoft.Extensions.DependencyInjection;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>Organization pages (executive phase 1, G4): the clinicians who bill Medicare through an organization.</summary>
public class OrganizationControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static string DomainPath => $"{BaseApiUrl}{OrganizationController.ControllerMainPath}";

    private record OrganizationDto(string Npi, string Name, int ClinicianCount);

    private record ClinicianDto(string Npi);

    [Fact]
    public async Task Leaderboard_IsNotCapturedByTheNpiRoute()
    {
        var response = await _client.GetAsync($"{DomainPath}/leaderboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await ReadOk<PagedResponse<OrganizationDto>>(response);
        Assert.NotNull(page.Items);
    }

    private void SeedBilling()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        if (context.ProviderBillingOrganization.Any())
        {
            return;
        }

        var ids = context.Provider.Where(x => x.Npi == MockNpis.SmithJane || x.Npi == MockNpis.PatelAnilMd || x.Npi == MockNpis.GeneralHospital).ToDictionary(x => x.Npi, x => x.Id);
        foreach (var clinician in new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd })
        {
            context.ProviderBillingOrganization.Add(new Nullref.NpiData.DataStorage.Entity.ProviderBillingOrganization
            {
                ProviderId = ids[clinician],
                OrganizationProviderId = ids[MockNpis.GeneralHospital],
                IndividualEnrollmentId = "I" + clinician,
                OrganizationEnrollmentId = "O" + MockNpis.GeneralHospital,
                ComputedTimestamp = DateTime.UtcNow,
            });
        }

        context.SaveChanges();
    }

    [Fact]
    public async Task Get_AnOrganization_ReturnsItsCountsAndItsClinicians()
    {
        SeedBilling();

        var organization = await ReadOk<OrganizationDto>(await _client.GetAsync($"{DomainPath}/{MockNpis.GeneralHospital}"));
        Assert.Equal(MockNpis.GeneralHospital, organization.Npi);
        Assert.Equal(2, organization.ClinicianCount);

        var clinicians = await ReadOk<PagedResponse<ClinicianDto>>(await _client.GetAsync($"{DomainPath}/{MockNpis.GeneralHospital}/clinicians"));
        Assert.Equal(2, clinicians.TotalItems);

        var board = await ReadOk<PagedResponse<OrganizationDto>>(await _client.GetAsync($"{DomainPath}/leaderboard"));
        Assert.Equal([MockNpis.GeneralHospital], board.Items.Select(x => x.Npi).ToList());
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345678901")]
    [InlineData("abcdefghij")]
    public async Task Get_MalformedNpi_Returns404(string npi)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{npi}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{npi}/clinicians")).StatusCode);
    }

    [Fact]
    public async Task Get_AnIndividualNpi_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{DomainPath}/{MockNpis.SmithJane}")).StatusCode);
    }
}
