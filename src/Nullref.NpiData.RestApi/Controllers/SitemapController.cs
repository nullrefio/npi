using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The XML sitemap for search engines (plan W9.2): <c>/sitemap.xml</c> is the index and <c>/sitemap-{section}-{page}.xml</c> the files of at most 50,000 URLs.
/// Not versioned and not part of the API description: a crawler asks for these paths at the site's root, so the reverse proxy in front of the site has to
/// send them here (see <c>deploy/README.md</c>). URLs are absolute, built from <c>Site:BaseUrl</c> (<c>SiteSettings</c>).
/// </summary>
[ApiVersionNeutral]
[ApiExplorerSettings(IgnoreApi = true)]
public class SitemapController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    internal const string IndexPath = "sitemap.xml";

    /// <summary>The section is lowercase letters only (no hyphen), so the file name splits into section and page without guessing.</summary>
    internal const string FilePath = "sitemap-{section:regex(^[[a-z]]{{1,20}}$)}-{page:int:min(1)}.xml";

    [SwaggerOperation(Summary = "The sitemap index")]
    [HttpGet(IndexPath)]
    public async Task<ContentResult> GetIndex()
    {
        var index = await _mediator.Send(new IndexSitemapQuery());
        var root = new XElement(Ns + "sitemapindex",
            index.Sections.SelectMany(s => Enumerable.Range(1, s.Pages).Select(p =>
                new XElement(Ns + "sitemap", new XElement(Ns + "loc", $"{index.BaseUrl}/sitemap-{s.Section}-{p}.xml")))));
        return Xml(root);
    }

    [SwaggerOperation(Summary = "One sitemap file")]
    [HttpGet(FilePath)]
    public async Task<ContentResult> GetFile([Required, FromRoute] string section, [Required, FromRoute] int page)
    {
        var file = await _mediator.Send(new PageSitemapQuery(section, page));
        var root = new XElement(Ns + "urlset",
            file.Urls.Select(u => new XElement(Ns + "url",
                new XElement(Ns + "loc", file.BaseUrl + u.Path),
                u.LastModified is null ? null : new XElement(Ns + "lastmod", u.LastModified))));
        return Xml(root);
    }

    private ContentResult Xml(XElement root)
    {
        Response.Headers.CacheControl = "public, max-age=3600";
        return Content(new XDocument(new XDeclaration("1.0", "utf-8", null), root).ToString(SaveOptions.DisableFormatting), "application/xml; charset=utf-8");
    }
}
