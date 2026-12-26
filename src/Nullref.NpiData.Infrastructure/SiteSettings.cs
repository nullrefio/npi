using Microsoft.Extensions.Configuration;

namespace Nullref.NpiData.Infrastructure;

/// <summary>The <c>Site</c> section: the public host the sitemap's absolute URLs use (plan W9.2). Defaults to <c>https://npidata.cc</c>.</summary>
public sealed record SiteSettings
{
    public const string SectionName = "Site";
    public const string DefaultBaseUrl = "https://npidata.cc";

    private readonly string _baseUrl = DefaultBaseUrl;

    /// <summary>The site's origin, no trailing slash. A blank value falls back to the default.</summary>
    public string BaseUrl
    {
        get => _baseUrl;
        init => _baseUrl = string.IsNullOrWhiteSpace(value) ? DefaultBaseUrl : value.Trim().TrimEnd('/');
    }

    public static SiteSettings From(IConfiguration configuration)
        => configuration.GetSection(SectionName).Get<SiteSettings>() ?? new SiteSettings();
}
