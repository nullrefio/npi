using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace Nullref.NpiData.DataStorage.Ops;

/// <summary>
/// How often each source is expected to load, from the <c>SourceCadence</c> configuration section: a source name
/// (an <see cref="ImportFileKindConstants"/> name) mapped to a cadence such as <c>35d</c> or <c>36h</c>. A source that
/// is listed is monitored; <c>off</c> (or leaving it out) switches monitoring off. A name or cadence that cannot be
/// read fails fast, by name, so a typo cannot silently stop a source from being watched (plan W1.2).
/// </summary>
public sealed partial class SourceCadenceSettings
{
    public const string SectionName = "SourceCadence";

    public IReadOnlyDictionary<ImportFileKindConstants, TimeSpan> Cadences { get; }

    public SourceCadenceSettings(IReadOnlyDictionary<ImportFileKindConstants, TimeSpan> cadences)
    {
        Cadences = cadences;
    }

    public static SourceCadenceSettings Empty { get; } = new(new Dictionary<ImportFileKindConstants, TimeSpan>());

    public static SourceCadenceSettings From(IConfiguration configuration)
    {
        var raw = configuration.GetSection(SectionName).Get<Dictionary<string, string>>() ?? [];
        return Parse(raw);
    }

    public static SourceCadenceSettings Parse(IReadOnlyDictionary<string, string> raw)
    {
        var cadences = new Dictionary<ImportFileKindConstants, TimeSpan>();
        foreach (var (name, text) in raw)
        {
            if (!Enum.TryParse<ImportFileKindConstants>(name, ignoreCase: true, out var kind) || kind == ImportFileKindConstants.Unknown || !Enum.IsDefined(kind))
            {
                throw new InvalidOperationException($"{SectionName}:{name} is not a source name.");
            }

            if (string.Equals(text?.Trim(), "off", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!TryParseCadence(text, out var cadence))
            {
                throw new InvalidOperationException($"{SectionName}:{name} must look like 35d or 36h (or off), got '{text}'.");
            }

            cadences[kind] = cadence;
        }

        return new SourceCadenceSettings(cadences);
    }

    /// <summary>Reads <c>35d</c> (days) or <c>36h</c> (hours). Zero and negative cadences are refused.</summary>
    public static bool TryParseCadence(string? text, out TimeSpan cadence)
    {
        cadence = default;
        if (text is null)
        {
            return false;
        }

        var match = CadenceRegex().Match(text.Trim());
        if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount < 1)
        {
            return false;
        }

        cadence = char.ToLowerInvariant(match.Groups[2].Value[0]) == 'd' ? TimeSpan.FromDays(amount) : TimeSpan.FromHours(amount);
        return true;
    }

    [GeneratedRegex(@"^(\d{1,5})\s*([dDhH])$")]
    private static partial Regex CadenceRegex();
}

/// <summary>One monitored source's freshness.</summary>
public sealed record SourceFreshness(
    ImportFileKindConstants Kind,
    TimeSpan Cadence,
    DateTime? LastSucceeded,
    DateTime? DueBy,
    SourceFreshnessConstants State);

/// <summary>
/// Judges every monitored source against its cadence. NPPES is one registry loaded two ways (the monthly full file,
/// then weekly files), so a source configured as <c>NppesFull</c> counts a weekly load as a load too, exactly as the
/// site's "data current as of" date does.
/// </summary>
public static class SourceFreshnessEvaluator
{
    public static IReadOnlyList<SourceFreshness> Evaluate(
        SourceCadenceSettings settings,
        IReadOnlyDictionary<ImportFileKindConstants, DateTime> lastSucceeded,
        DateTime utcNow)
    {
        var result = new List<SourceFreshness>();
        foreach (var (kind, cadence) in settings.Cadences.OrderBy(x => (int)x.Key))
        {
            var last = LastFor(kind, lastSucceeded);
            if (last is null)
            {
                result.Add(new SourceFreshness(kind, cadence, null, null, SourceFreshnessConstants.Missing));
                continue;
            }

            var due = last.Value + cadence;
            result.Add(new SourceFreshness(kind, cadence, last, due, utcNow > due ? SourceFreshnessConstants.Stale : SourceFreshnessConstants.Fresh));
        }

        return result;
    }

    private static DateTime? LastFor(ImportFileKindConstants kind, IReadOnlyDictionary<ImportFileKindConstants, DateTime> lastSucceeded)
    {
        DateTime? best = lastSucceeded.TryGetValue(kind, out var own) ? own : null;
        if (kind == ImportFileKindConstants.NppesFull && lastSucceeded.TryGetValue(ImportFileKindConstants.NppesWeekly, out var weekly) && (best is null || weekly > best))
        {
            best = weekly;
        }

        return best;
    }

    /// <summary>The finish time of the last succeeded run of each source kind.</summary>
    public static async Task<IReadOnlyDictionary<ImportFileKindConstants, DateTime>> ReadLastSucceeded(DataContext context, CancellationToken cancellationToken = default)
    {
        var rows = await context.ImportRun.AsNoTracking()
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded && x.FinishedTimestamp != null)
            .GroupBy(x => x.FileKind)
            .Select(g => new { Kind = g.Key, Last = g.Max(x => x.FinishedTimestamp) })
            .ToListAsync(cancellationToken);
        return rows.Where(x => x.Last != null).ToDictionary(x => x.Kind, x => x.Last!.Value);
    }

    /// <summary>The overall status for a set of freshness results and a database that answered.</summary>
    public static HealthStatusConstants Overall(bool databaseReachable, IEnumerable<SourceFreshness> sources)
    {
        if (!databaseReachable)
        {
            return HealthStatusConstants.Unhealthy;
        }

        return sources.Any(x => x.State != SourceFreshnessConstants.Fresh) ? HealthStatusConstants.Degraded : HealthStatusConstants.Healthy;
    }

    /// <summary>
    /// Whether a stale source should raise an alert in a check that runs once a day: on the day it became stale, then
    /// once a week while it stays stale. Stateless, so the check needs nowhere to remember what it already said.
    /// </summary>
    public static bool ShouldAlert(SourceFreshness source, DateTime utcNow)
    {
        if (source.State != SourceFreshnessConstants.Stale || source.DueBy is not { } due)
        {
            return false;
        }

        var days = (int)Math.Floor((utcNow - due).TotalDays);
        return days >= 0 && days % 7 == 0;
    }
}
