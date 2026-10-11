using System.Text;

namespace Nullref.NpiData.Domain.Types;

/// <summary>URL slugs for the landing pages (plan W9): lowercase letters and digits joined with hyphens. Deterministic, so the importer and the API agree without sharing a table.</summary>
public static class Slugs
{
    public const int MaxLength = 80;

    /// <summary>"St. Mary's & Co" becomes <c>st-marys-and-co</c>. Returns an empty string when nothing letter-like is left.</summary>
    public static string Make(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        var pendingHyphen = false;
        foreach (var c in text.Trim())
        {
            if (c == '\'' || c == '’')
            {
                continue; // St. Mary's -> marys, not mary-s
            }

            if (c == '&')
            {
                pendingHyphen = builder.Length > 0;
                builder.Append(pendingHyphen ? "-and" : "and");
                pendingHyphen = true;
                continue;
            }

            if (char.IsAsciiLetterOrDigit(c))
            {
                if (pendingHyphen && builder.Length > 0)
                {
                    builder.Append('-');
                }

                pendingHyphen = false;
                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                pendingHyphen = true;
            }
        }

        var slug = builder.ToString();
        return slug.Length <= MaxLength ? slug : slug[..MaxLength].TrimEnd('-');
    }

    /// <summary>The slug of a NUCC taxonomy: its classification, then its specialization when it has one.</summary>
    public static string ForTaxonomy(string classification, string? specialization) =>
        Make(string.IsNullOrWhiteSpace(specialization) ? classification : $"{classification} {specialization}");
}

/// <summary>The numbers the landing pages and their sitemap agree on (plan W9, decision W-D10).</summary>
public static class LandingRules
{
    /// <summary>A page is indexable (in the sitemap, without <c>noindex</c>) only when its search returns at least this many active providers.</summary>
    public const int IndexingThreshold = 5;

    /// <summary>One city name becomes a page per county only when at least two counties each hold this share of its providers...</summary>
    public const double SplitMinShare = 0.30;

    /// <summary>... and at least this many.</summary>
    public const int SplitMinProviders = 25;
}
