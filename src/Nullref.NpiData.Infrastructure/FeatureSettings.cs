using Microsoft.Extensions.Configuration;

namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// The <c>Features</c> section: switches for features that are built but not released (plan W-D8). Both default to <b>off</b> and are turned
/// on by recording the legal review outcome in <c>src/AGENTS.md</c> and setting <c>Features__BulkVerify</c> / <c>Features__ExclusionBanner</c>
/// to <c>true</c> in the deployment's <c>.env</c>. This is the one allowed configuration gate: it hides unreleased features, it does not
/// control who may use the site.
/// </summary>
public sealed record FeatureSettings
{
    public const string SectionName = "Features";

    /// <summary>The bulk verify upload and its endpoint (W4.1). When off the endpoint answers 404 and the page is not linked.</summary>
    public bool BulkVerify { get; init; }

    /// <summary>The public HHS-OIG exclusion notice at the top of a provider page. When off the page shows no banner.</summary>
    public bool ExclusionBanner { get; init; }

    public static FeatureSettings From(IConfiguration configuration)
        => configuration.GetSection(SectionName).Get<FeatureSettings>() ?? new FeatureSettings();
}
