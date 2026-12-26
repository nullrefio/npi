using System.Globalization;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Sitemap.Services;

public interface ISitemapService
{
    /// <summary>The sitemap index: every section and its file count.</summary>
    [QueryMethod("Index")]
    Task<SitemapIndexModel> GetIndex();

    /// <summary>One sitemap file (1-based page) of a section.</summary>
    [QueryMethod("Page")]
    Task<SitemapPageModel> GetPage(string section, int page);
}

/// <summary>
/// The sitemap (plan W9.2): what to tell a search engine about. Provider pages are the active providers; landing pages are listed only from five providers
/// (the same <see cref="LandingRules.IndexingThreshold"/> that marks a page indexable); price pages are the HCPCS codes of the newest fee schedule year;
/// shortage pages are the counties with at least one shortage or underserved designation. Paths only: the controller adds the site's base URL.
/// </summary>
[ScopedLifetime]
public class SitemapService : ServiceBase, ISitemapService
{
    /// <summary>The sitemaps protocol limit per file.</summary>
    public const int UrlsPerFile = 50_000;

    public const string PagesSection = "pages";
    public const string ProvidersSection = "providers";
    public const string SpecialtySection = "specialty";
    public const string SpecialtyCitySection = "specialtycity";
    public const string LocationSection = "location";
    public const string PriceSection = "price";
    public const string ShortageSection = "shortage";
    public const string OrganizationSection = "organization";
    public const string MarketSection = "market";

    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    /// <summary>The pages worth indexing that are not data: the hubs, the tools and the legal pages. <c>/search</c> is left out on purpose (it is <c>noindex</c>).</summary>
    internal static readonly string[] StaticPaths =
    [
        "/", "/specialty", "/location", "/equipment-suppliers", "/shortage-areas", "/price", "/va-facility", "/changes", "/organizations", "/market", "/ownership", "/staffing-demand", "/sources", "/about", "/documentation",
        "/terms", "/privacy", "/data-disclaimer",
    ];

    private readonly ILandingService _landing;
    private readonly SiteSettings _site;

    public SitemapService(IServiceConfiguration serviceConfiguration, ILandingService landing, SiteSettings site)
        : base(serviceConfiguration)
    {
        _landing = landing.ThrowIfArgumentNull();
        _site = site.ThrowIfArgumentNull();
    }

    public async Task<SitemapIndexModel> GetIndex()
    {
        var sections = new List<SitemapSectionModel> { new() { Section = PagesSection, Pages = 1 } };
        var counts = new (string Section, Func<Task<int>> Count)[]
        {
            (ProvidersSection, CountProviders),
            (SpecialtySection, async () => (await SpecialtyPaths()).Count),
            (SpecialtyCitySection, CountSpecialtyCities),
            (LocationSection, async () => (await LocationPaths()).Count),
            (PriceSection, async () => (await PricePaths()).Count),
            (ShortageSection, async () => (await ShortagePaths()).Count),
            (OrganizationSection, async () => (await OrganizationPaths()).Count),
            (MarketSection, async () => (await MarketPaths()).Count),
        };
        foreach (var (section, count) in counts)
        {
            var total = await count();
            if (total > 0)
            {
                sections.Add(new SitemapSectionModel { Section = section, Pages = (total + UrlsPerFile - 1) / UrlsPerFile });
            }
        }

        return new SitemapIndexModel { BaseUrl = _site.BaseUrl, Sections = sections };
    }

    public async Task<SitemapPageModel> GetPage(string section, int page)
    {
        if (page < 1)
        {
            throw new EntityNotFoundException($"sitemap:{section}:{page}");
        }

        var urls = section switch
        {
            PagesSection when page == 1 => StaticPaths.Select(x => new SitemapUrlModel { Path = x }).ToList(),
            ProvidersSection => await ProviderPage(page),
            SpecialtySection => Slice(await SpecialtyPaths(), page),
            SpecialtyCitySection => await SpecialtyCityPage(page),
            LocationSection => Slice(await LocationPaths(), page),
            PriceSection => Slice(await PricePaths(), page),
            ShortageSection => Slice(await ShortagePaths(), page),
            OrganizationSection => Slice(await OrganizationPaths(), page),
            MarketSection => Slice(await MarketPaths(), page),
            _ => null,
        };
        if (urls is null || urls.Count == 0)
        {
            throw new EntityNotFoundException($"sitemap:{section}:{page}");
        }

        return new SitemapPageModel { BaseUrl = _site.BaseUrl, Urls = urls };
    }

    private static List<SitemapUrlModel> Slice(IReadOnlyList<string> paths, int page) =>
        paths.Skip((page - 1) * UrlsPerFile).Take(UrlsPerFile).Select(x => new SitemapUrlModel { Path = x }).ToList();

    private IQueryable<DbEntity.Provider> ActiveProviders() =>
        _context.Provider.AsNoTracking().Where(x => x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate);

    private async Task<int> CountProviders()
    {
        if (_localCache.TryGet("sitemap-provider-count", out int? cached) && cached is not null)
        {
            return cached.Value;
        }

        var count = await ActiveProviders().CountAsync();
        _localCache.GetOrAdd("sitemap-provider-count", (int?)count, CacheTime);
        return count;
    }

    private async Task<List<SitemapUrlModel>> ProviderPage(int page)
    {
        var rows = await ActiveProviders().OrderBy(x => x.Npi)
            .Skip((page - 1) * UrlsPerFile).Take(UrlsPerFile)
            .Select(x => new { x.Npi, x.LastUpdateDate })
            .ToListAsync();
        return rows.Select(x => new SitemapUrlModel { Path = $"/provider/{x.Npi}", LastModified = x.LastUpdateDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }).ToList();
    }

    private async Task<IReadOnlyList<string>> SpecialtyPaths() => await Cached("sitemap-specialty", async () =>
    {
        var slugs = await _landing.SlugsByCode();
        var rows = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.CitySlug == string.Empty && x.TaxonomyCode != string.Empty)
            .Select(x => new { x.TaxonomyCode, x.State, x.ProviderCount })
            .ToListAsync();
        var paths = new List<string>();
        foreach (var group in rows.Where(x => slugs.ContainsKey(x.TaxonomyCode)).GroupBy(x => x.TaxonomyCode).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var slug = slugs[group.Key];
            if (group.Sum(x => x.ProviderCount) >= LandingRules.IndexingThreshold)
            {
                paths.Add($"/specialty/{slug}");
            }

            paths.AddRange(group.Where(x => x.ProviderCount >= LandingRules.IndexingThreshold && UsStates.Find(x.State) is not null)
                .OrderBy(x => x.State, StringComparer.Ordinal)
                .Select(x => $"/specialty/{slug}/{x.State.ToLowerInvariant()}"));
        }

        return paths;
    });

    private IQueryable<DbEntity.LandingSpecialtyArea> CityRows() =>
        _context.LandingSpecialtyArea.AsNoTracking().Where(x => x.CitySlug != string.Empty && x.ProviderCount >= LandingRules.IndexingThreshold);

    private async Task<int> CountSpecialtyCities()
    {
        if (_localCache.TryGet("sitemap-specialtycity-count", out int? cached) && cached is not null)
        {
            return cached.Value;
        }

        var count = await CityRows().CountAsync();
        _localCache.GetOrAdd("sitemap-specialtycity-count", (int?)count, CacheTime);
        return count;
    }

    private async Task<List<SitemapUrlModel>> SpecialtyCityPage(int page)
    {
        var slugs = await _landing.SlugsByCode();
        var rows = await CityRows().OrderBy(x => x.State).ThenBy(x => x.CitySlug).ThenBy(x => x.TaxonomyCode)
            .Skip((page - 1) * UrlsPerFile).Take(UrlsPerFile)
            .Select(x => new { x.TaxonomyCode, x.State, x.CitySlug })
            .ToListAsync();
        return rows.Where(x => slugs.ContainsKey(x.TaxonomyCode))
            .Select(x => new SitemapUrlModel { Path = $"/specialty/{slugs[x.TaxonomyCode]}/{x.State.ToLowerInvariant()}/{x.CitySlug}" })
            .ToList();
    }

    private async Task<IReadOnlyList<string>> LocationPaths() => await Cached("sitemap-location", async () =>
    {
        var states = await _context.LandingSpecialtyArea.AsNoTracking()
            .Where(x => x.CitySlug == string.Empty && x.TaxonomyCode == string.Empty && x.ProviderCount >= LandingRules.IndexingThreshold)
            .Select(x => x.State).ToListAsync();
        var cities = await _context.LandingCity.AsNoTracking()
            .Where(x => x.ProviderCount >= LandingRules.IndexingThreshold)
            .Select(x => new { x.State, x.CitySlug }).ToListAsync();
        return states.Where(x => UsStates.Find(x) is not null).OrderBy(x => x, StringComparer.Ordinal).Select(x => $"/location/{x.ToLowerInvariant()}")
            .Concat(cities.OrderBy(x => x.State, StringComparer.Ordinal).ThenBy(x => x.CitySlug, StringComparer.Ordinal)
                .Select(x => $"/location/{x.State.ToLowerInvariant()}/{x.CitySlug}"))
            .ToList();
    });

    private async Task<IReadOnlyList<string>> PricePaths() => await Cached("sitemap-price", async () =>
    {
        var year = await _context.FeeScheduleRate.AsNoTracking().MaxAsync(x => (int?)x.Year);
        if (year is null)
        {
            return new List<string>();
        }

        var codes = await _context.FeeScheduleRate.AsNoTracking().Where(x => x.Year == year).Select(x => x.HcpcsCode).Distinct().ToListAsync();
        return codes.Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).Distinct().OrderBy(x => x, StringComparer.Ordinal).Select(x => $"/price/{x}").ToList();
    });

    private async Task<IReadOnlyList<string>> ShortagePaths() => await Cached("sitemap-shortage", async () =>
    {
        var hpsa = await _context.ShortageArea.AsNoTracking().Select(x => x.CountyFips).Distinct().ToListAsync();
        var mua = await _context.UnderservedArea.AsNoTracking().Select(x => x.CountyFips).Distinct().ToListAsync();
        return hpsa.Concat(mua).Where(x => x.Length == 5).Distinct().OrderBy(x => x, StringComparer.Ordinal).Select(x => $"/shortage-areas/{x}").ToList();
    });

    /// <summary>Organization pages are listed only from <see cref="OrganizationService.SitemapMinClinicians"/> clinicians who bill Medicare through them.</summary>
    private async Task<IReadOnlyList<string>> OrganizationPaths() => await Cached("sitemap-organization", async () =>
    {
        var ids = await _context.ProviderBillingOrganization.AsNoTracking()
            .GroupBy(x => x.OrganizationProviderId)
            .Where(g => g.Count() >= OrganizationService.SitemapMinClinicians)
            .Select(g => g.Key).ToListAsync();
        var npis = await _context.Provider.AsNoTracking().Where(x => ids.Contains(x.Id)).Select(x => x.Npi).ToListAsync();
        return npis.OrderBy(x => x, StringComparer.Ordinal).Select(x => $"/organization/{x}").ToList();
    });

    /// <summary>
    /// Market briefs: the national page of every specialty, and the state page where the state has at least <see cref="LandingRules.IndexingThreshold"/> clinicians in the
    /// specialty. Metro and county pairs are left out on purpose: there are too many low-value URLs.
    /// </summary>
    private async Task<IReadOnlyList<string>> MarketPaths() => await Cached("sitemap-market", async () =>
    {
        var slugs = await _landing.SlugsByCode();
        var rows = await _context.MarketSupply.AsNoTracking()
            .GroupBy(x => new { x.TaxonomyCode, State = x.CountyFips.Substring(0, 2) })
            .Select(g => new { g.Key.TaxonomyCode, g.Key.State, Count = g.Sum(x => x.ProviderCount) })
            .ToListAsync();
        var paths = new List<string>();
        foreach (var group in rows.Where(x => slugs.ContainsKey(x.TaxonomyCode)).GroupBy(x => x.TaxonomyCode).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var slug = slugs[group.Key];
            if (group.Sum(x => x.Count) >= LandingRules.IndexingThreshold)
            {
                paths.Add($"/market/{slug}");
            }

            paths.AddRange(group.Where(x => x.Count >= LandingRules.IndexingThreshold)
                .Select(x => new { State = UsStates.All.FirstOrDefault(s => s.Fips == x.State) })
                .Where(x => x.State is not null)
                .OrderBy(x => x.State!.Code, StringComparer.Ordinal)
                .Select(x => $"/market/{slug}/{x.State!.Code.ToLowerInvariant()}"));
        }

        return paths;
    });

    private async Task<IReadOnlyList<string>> Cached(string key, Func<Task<List<string>>> build)
    {
        if (_localCache.TryGet(key, out List<string>? cached) && cached is not null)
        {
            return cached;
        }

        var built = await build();
        _localCache.GetOrAdd(key, built, CacheTime);
        return built;
    }
}
