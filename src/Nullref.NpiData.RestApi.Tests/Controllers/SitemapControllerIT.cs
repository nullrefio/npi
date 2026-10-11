using System.Net;
using System.Xml.Linq;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

public class SitemapControllerIT(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper) : IntegrationTestBase(factory, outputHelper)
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    [Fact]
    public async Task Index_IsXml_AtTheRoot_WithAbsoluteFileUrls()
    {
        var response = await _client.GetAsync("/sitemap.xml");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("application/xml", response.Content.Headers.ContentType?.ToString());
        var locs = XDocument.Parse(await response.Content.ReadAsStringAsync()).Descendants(Ns + "loc").Select(x => x.Value).ToList();
        Assert.Contains("https://npidata.cc/sitemap-pages-1.xml", locs);
        Assert.Contains("https://npidata.cc/sitemap-specialty-1.xml", locs);
    }

    [Fact]
    public async Task File_ListsAbsoluteUrls_AndAnUnknownOneIs404()
    {
        var doc = XDocument.Parse(await (await _client.GetAsync("/sitemap-specialty-1.xml")).Content.ReadAsStringAsync());
        Assert.Contains(doc.Descendants(Ns + "loc"), x => x.Value == "https://npidata.cc/specialty/family-medicine/ga");
        var providers = XDocument.Parse(await (await _client.GetAsync("/sitemap-providers-1.xml")).Content.ReadAsStringAsync());
        Assert.NotNull(providers.Descendants(Ns + "lastmod").FirstOrDefault());
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/sitemap-nope-1.xml")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/sitemap-pages-0.xml")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/sitemap-pages-x.xml")).StatusCode);
    }
}
