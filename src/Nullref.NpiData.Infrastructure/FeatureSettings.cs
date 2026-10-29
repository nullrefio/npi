using Microsoft.Extensions.Configuration;

namespace Nullref.NpiData.Infrastructure;

/// <summary>
/// The <c>Features</c> section: switches for features that are built but not released (plan W-D8). All default to <b>off</b> and are turned
/// on by recording the legal review outcome in <c>src/AGENTS.md</c> and setting <c>Features__BulkVerify</c> / <c>Features__ExclusionBanner</c> /
/// <c>Features__RecruiterSignals</c> to <c>true</c> in the deployment's <c>.env</c>. This is the one allowed configuration gate: it hides unreleased features, it does not
/// control who may use the site.
/// </summary>
public sealed record FeatureSettings
{
    public const string SectionName = "Features";

    /// <summary>The bulk verify upload and its endpoint (W4.1). When off the endpoint answers 404 and the page is not linked.</summary>
    public bool BulkVerify { get; init; }

    /// <summary>The public HHS-OIG exclusion notice at the top of a provider page. When off the page shows no banner.</summary>
    public bool ExclusionBanner { get; init; }

    /// <summary>
    /// The recruiter signal filters on the search (plan executive release, V-D11): licensed in several states, a recent out-of-state license, several billing
    /// organizations, group size, Medicare volume and a recent practice address change. Signals are dated facts about individuals, so they stay off until the legal
    /// review section for them is recorded in <c>docs/legal-review-brief.md</c>. When off the search ignores the filters, the presets and the provider page lines are hidden,
    /// and the export and bulk paths (which share the search) ignore them too.
    /// </summary>
    public bool RecruiterSignals { get; init; }

    public static FeatureSettings From(IConfiguration configuration)
        => configuration.GetSection(SectionName).Get<FeatureSettings>() ?? new FeatureSettings();
}
