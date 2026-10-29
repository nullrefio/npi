using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.Infrastructure;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.MockData;
using Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Services;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The sitemap (plan W9.2) over the mock data and the fixed landing fixture rows.</summary>
public class SitemapServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private SitemapService Service() => GetService<SitemapService>(GetService<LandingService>(), new SiteSettings());

    [Fact]
    public async Task Index_ListsEverySectionThatHasUrls_StartingWithThePages()
    {
        var index = await Service().GetIndex();
        var names = index.Sections.Select(x => x.Section).ToList();
        Assert.Equal("pages", names[0]);
        Assert.Contains("providers", names);
        Assert.Contains("specialty", names);
        Assert.Contains("specialtycity", names);
        Assert.Contains("location", names);
        Assert.All(index.Sections, x => Assert.Equal(1, x.Pages));
        Assert.All(names, x => Assert.DoesNotContain('-', x));
    }

    [Fact]
    public async Task TheBaseUrl_IsTheConfiguredSite_WithoutATrailingSlash()
    {
        var service = GetService<SitemapService>(GetService<LandingService>(), new SiteSettings { BaseUrl = "https://example.org/" });
        Assert.Equal("https://example.org", (await service.GetIndex()).BaseUrl);
        Assert.Equal("https://npidata.cc", new SiteSettings { BaseUrl = "  " }.BaseUrl);
    }

    [Fact]
    public async Task Pages_AreTheStaticPaths_WithoutSearch()
    {
        var page = await Service().GetPage("pages", 1);
        Assert.Contains(page.Urls, x => x.Path == "/specialty");
        Assert.DoesNotContain(page.Urls, x => x.Path.StartsWith("/search", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Providers_AreActiveOnly_WithTheirLastUpdate()
    {
        var page = await Service().GetPage("providers", 1);
        Assert.NotEmpty(page.Urls);
        Assert.All(page.Urls, x => Assert.Matches(@"^/provider/\d{10}$", x.Path));
        Assert.Equal(page.Urls.Select(x => x.Path).OrderBy(x => x, StringComparer.Ordinal), page.Urls.Select(x => x.Path));
    }

    [Fact]
    public async Task Specialty_ListsNationalAndStatePages_OnlyFromFiveProviders()
    {
        var paths = (await Service().GetPage("specialty", 1)).Urls.Select(x => x.Path).ToList();
        Assert.Contains("/specialty/family-medicine", paths);
        Assert.Contains("/specialty/family-medicine/ga", paths);
        Assert.DoesNotContain("/specialty/nurse-practitioner-family", paths); // 4 providers
    }

    [Fact]
    public async Task SpecialtyCity_AndLocation_ListTheCityPages()
    {
        var cityPaths = (await Service().GetPage("specialtycity", 1)).Urls.Select(x => x.Path).ToList();
        Assert.Contains("/specialty/family-medicine/ga/atlanta", cityPaths);
        var location = (await Service().GetPage("location", 1)).Urls.Select(x => x.Path).ToList();
        Assert.Contains("/location/ga", location);
        Assert.Contains("/location/ga/atlanta", location);
        Assert.DoesNotContain("/location/il", location); // 3 providers
    }

    [Fact]
    public async Task Organization_IsListedOnlyFromTwentyFiveBillingClinicians()
    {
        Assert.DoesNotContain((await Service().GetIndex()).Sections, x => x.Section == "organization");
        Assert.Contains("/organizations", (await Service().GetPage("pages", 1)).Urls.Select(x => x.Path));
        Assert.Contains("/ownership", (await Service().GetPage("pages", 1)).Urls.Select(x => x.Path));
        Assert.Contains("/staffing-demand", (await Service().GetPage("pages", 1)).Urls.Select(x => x.Path));

        var ids = await context.Provider.AsNoTracking().Where(x => x.Npi == MockNpis.SmithJane || x.Npi == MockNpis.GeneralHospital).ToDictionaryAsync(x => x.Npi, x => x.Id);
        for (var i = 0; i < OrganizationService.SitemapMinClinicians; i++)
        {
            context.ProviderBillingOrganization.Add(new DbEntity.ProviderBillingOrganization
            {
                ProviderId = ids[MockNpis.SmithJane],
                OrganizationProviderId = ids[MockNpis.GeneralHospital],
                IndividualEnrollmentId = $"I{i:D3}",
                OrganizationEnrollmentId = $"O{i:D3}",
                ComputedTimestamp = DateTime.UtcNow,
            });
        }

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Contains((await Service().GetIndex()).Sections, x => x.Section == "organization");
        Assert.Equal([$"/organization/{MockNpis.GeneralHospital}"], (await Service().GetPage("organization", 1)).Urls.Select(x => x.Path));
    }

    [Fact]
    public async Task Market_ListsTheHubAndTheSpecialtiesWithClinicians()
    {
        Assert.Contains("/market", (await Service().GetPage("pages", 1)).Urls.Select(x => x.Path));
        Assert.DoesNotContain((await Service().GetIndex()).Sections, x => x.Section == "market");

        context.MarketSupply.AddRange(
            new DbEntity.MarketSupply { CountyFips = "13121", TaxonomyCode = "207Q00000X", ProviderCount = 9, ComputedTimestamp = DateTime.UtcNow },
            new DbEntity.MarketSupply { CountyFips = "48453", TaxonomyCode = "207Q00000X", ProviderCount = 2, ComputedTimestamp = DateTime.UtcNow },
            new DbEntity.MarketSupply { CountyFips = "48453", TaxonomyCode = "363L00000X", ProviderCount = 4, ComputedTimestamp = DateTime.UtcNow });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        Assert.Contains((await Service().GetIndex()).Sections, x => x.Section == "market");
        // Texas has 2 family physicians (thin), so only Georgia has a state page; nurse practitioners (4) are too few anywhere.
        Assert.Equal(["/market/family-medicine", "/market/family-medicine/ga"], (await Service().GetPage("market", 1)).Urls.Select(x => x.Path));
    }

    [Fact]
    public async Task AnUnknownSectionOrAPastTheEndPage_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetPage("nope", 1));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetPage("pages", 2));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetPage("providers", 0));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().GetPage("providers", 99));
    }
}
