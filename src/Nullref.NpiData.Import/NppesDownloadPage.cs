using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Nullref.NpiData.Import;

/// <summary>A weekly incremental file: the changes made from <see cref="Start"/> to <see cref="End"/> (both inclusive).</summary>
public sealed record WeeklyFileLink(Uri Url, string ZipName, DateOnly Start, DateOnly End, int Version);

/// <summary>The monthly deactivation report, current as of <see cref="AsOf"/>.</summary>
public sealed record DeactivationFileLink(Uri Url, string ZipName, DateOnly AsOf, int Version);

/// <summary>The monthly full file. Its date range is only known from the CSV inside, so it has no dates here.</summary>
public sealed record FullFileLink(Uri Url, string ZipName, int Version);

/// <summary>What <c>NPI_Files.html</c> offers right now (the highest version of each kind).</summary>
public sealed record NppesDownloads(
    IReadOnlyList<WeeklyFileLink> Weekly,
    DeactivationFileLink? Deactivation,
    FullFileLink? Full);

/// <summary>The page layout or the file names are not what this importer was written for.</summary>
public sealed class NppesPageException(string message) : Exception(message);

/// <summary>
/// Reads the CMS download page and picks out the three sections the updater needs:
/// <c>Weekly Incremental NPI Files Version n</c>, <c>Monthly NPI Deactivation File Version n</c> and
/// <c>Monthly NPPES Downloadable File Version n</c>. Sections are found by their <c>&lt;h2&gt;</c> heading text, links by
/// <c>href</c>, and the dates come from the file names (<c>MMDDYY</c>), so a change of version (V.2 to V.3) or of
/// the page's styling does not matter, but a change of the headings or file names stops the run with a clear message
/// instead of silently doing nothing.
/// </summary>
public static partial class NppesDownloadPage
{
    public const string DefaultUrl = "https://download.cms.gov/nppes/NPI_Files.html";

    [GeneratedRegex(@"<h2\b[^>]*>(?<text>.*?)</h2>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"<a\b[^>]*?\bhref\s*=\s*(?:'(?<url>[^']*)'|""(?<url>[^""]*)"")", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"^Weekly Incremental NPI Files Version (?<v>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyHeading();

    [GeneratedRegex(@"^Monthly NPI Deactivation File Version (?<v>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex DeactivationHeading();

    [GeneratedRegex(@"^Monthly NPPES Downloadable File Version (?<v>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex FullHeading();

    [GeneratedRegex(@"^NPPES_Data_Dissemination_(?<s>\d{6})_(?<e>\d{6})_Weekly_V(?<v>\d+)\.zip$", RegexOptions.IgnoreCase)]
    private static partial Regex WeeklyFileName();

    [GeneratedRegex(@"^NPPES_Deactivated_NPI_Report_(?<d>\d{6})_V(?<v>\d+)\.zip$", RegexOptions.IgnoreCase)]
    private static partial Regex DeactivationFileName();

    [GeneratedRegex(@"^NPPES_Data_Dissemination_[A-Za-z]+_\d{4}_V(?<v>\d+)\.zip$", RegexOptions.IgnoreCase)]
    private static partial Regex FullFileName();

    public static NppesDownloads Parse(string html, Uri pageUrl)
    {
        ArgumentNullException.ThrowIfNull(html);

        var headings = HeadingRegex().Matches(html);
        var weekly = new List<WeeklyFileLink>();
        var deactivation = new List<DeactivationFileLink>();
        var full = new List<FullFileLink>();

        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var title = Clean(heading.Groups["text"].Value);
            var bodyStart = heading.Index + heading.Length;
            var bodyEnd = i + 1 < headings.Count ? headings[i + 1].Index : html.Length;
            var body = html[bodyStart..bodyEnd];

            if (WeeklyHeading().IsMatch(title))
            {
                foreach (var (url, name) in Links(body, pageUrl))
                {
                    var m = WeeklyFileName().Match(name);
                    if (!m.Success)
                    {
                        throw new NppesPageException($"Unexpected file name '{name}' in the weekly section; expected NPPES_Data_Dissemination_MMDDYY_MMDDYY_Weekly_Vn.zip.");
                    }

                    weekly.Add(new WeeklyFileLink(url, name, ParseDate(m.Groups["s"].Value), ParseDate(m.Groups["e"].Value), int.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture)));
                }
            }
            else if (DeactivationHeading().IsMatch(title))
            {
                foreach (var (url, name) in Links(body, pageUrl))
                {
                    var m = DeactivationFileName().Match(name);
                    if (!m.Success)
                    {
                        throw new NppesPageException($"Unexpected file name '{name}' in the deactivation section; expected NPPES_Deactivated_NPI_Report_MMDDYY_Vn.zip.");
                    }

                    deactivation.Add(new DeactivationFileLink(url, name, ParseDate(m.Groups["d"].Value), int.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture)));
                }
            }
            else if (FullHeading().IsMatch(title))
            {
                foreach (var (url, name) in Links(body, pageUrl))
                {
                    var m = FullFileName().Match(name);
                    if (!m.Success)
                    {
                        throw new NppesPageException($"Unexpected file name '{name}' in the monthly full file section.");
                    }

                    full.Add(new FullFileLink(url, name, int.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture)));
                }
            }
        }

        if (weekly.Count == 0)
        {
            throw new NppesPageException("The page has no 'Weekly Incremental NPI Files Version n' section with files. CMS may have changed the page.");
        }

        // Only the newest format version is used (V.1 was retired on 2026-03-03; a V.3 would win over V.2 automatically).
        var weeklyVersion = weekly.Max(x => x.Version);
        return new NppesDownloads(
            weekly.Where(x => x.Version == weeklyVersion).OrderBy(x => x.Start).ToList(),
            deactivation.OrderByDescending(x => x.Version).ThenByDescending(x => x.AsOf).FirstOrDefault(),
            full.OrderByDescending(x => x.Version).FirstOrDefault());
    }

    private static IEnumerable<(Uri Url, string Name)> Links(string body, Uri pageUrl)
    {
        foreach (Match match in LinkRegex().Matches(body))
        {
            var href = WebUtility.HtmlDecode(match.Groups["url"].Value).Trim();
            if (!href.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var url = new Uri(pageUrl, href);
            yield return (url, Path.GetFileName(url.LocalPath));
        }
    }

    private static string Clean(string html) => Regex.Replace(WebUtility.HtmlDecode(TagRegex().Replace(html, " ")), @"\s+", " ").Trim();

    private static DateOnly ParseDate(string mmddyy) =>
        DateOnly.ParseExact(mmddyy, "MMddyy", CultureInfo.InvariantCulture);
}
