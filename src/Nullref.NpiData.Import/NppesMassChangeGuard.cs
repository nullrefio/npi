using Microsoft.Extensions.Logging;
using Npgsql;

namespace Nullref.NpiData.Import;

/// <summary>The guard refused a file or report that looks broken (a truncated file, a layout shift, a flood of deactivations). Carries the reason; the run is recorded as failed with it.</summary>
public sealed class MassChangeException(string message) : InvalidOperationException(message);

/// <summary>
/// The NPPES mass-change guard (ops gap from <c>STATUS-easy-wins.md</c>: only snapshot sources had one). The snapshot importer rolls a whole
/// run back; NPPES commits one batch at a time, so the guard has to act <b>before the first batch is written</b>:
/// <list type="bullet">
/// <item><b>Monthly full file, size.</b> A file smaller than <see cref="MinFullFileShare"/> of the largest full file ever loaded is a truncated download. The registry only grows.</item>
/// <item><b>Monthly full file, sample.</b> <see cref="SampleSegments"/> places spread over the file are read, hashed with the importer's own mapper and compared with the stored
/// <c>source_hash</c>. A normal month changes a small part of the registry; when more than <see cref="MaxChangedShare"/> of the sampled providers that already exist differ,
/// the layout or the encoding probably changed and every row would be rewritten.</item>
/// <item><b>Weekly file, size.</b> A weekly file bigger than <see cref="MaxWeeklyFileShare"/> of the full file is a full file in disguise or a broken one.</item>
/// <item><b>Deactivation report.</b> The run stops once it has set more than <see cref="MaxDeactivationShare"/> of the registry (and at least <see cref="DeactivationFloor"/>) as deactivated. Batches
/// already applied stay applied (each is its own transaction), so the message says how many.</item>
/// </list>
/// The guard needs a baseline (a finished full load); on the first load there is nothing to compare with and nothing is checked. <c>--AcceptMassChange=true</c> switches it off for one run.
/// </summary>
public static class NppesMassChangeGuard
{
    public const double MinFullFileShare = 0.80;
    public const double MaxWeeklyFileShare = 0.10;
    public const double MaxChangedShare = 0.25;
    public const double MaxDeactivationShare = 0.02;
    public const long DeactivationFloor = 1_000;
    public const int SampleSegments = 20;
    public const int SegmentRows = 500;
    public const int MinSampleExisting = 1_000;

    /// <summary>The reason a full file of this size is refused, or null. <paramref name="largestPreviousFullBytes"/> is null when no full file was loaded before.</summary>
    public static string? CheckFullFileSize(long fileBytes, long? largestPreviousFullBytes)
    {
        if (largestPreviousFullBytes is not { } previous || previous <= 0 || fileBytes >= previous * MinFullFileShare)
        {
            return null;
        }

        return $"The file is {fileBytes:N0} bytes, only {fileBytes * 100.0 / previous:N0}% of the largest full file loaded before ({previous:N0} bytes). It looks like an incomplete download.";
    }

    /// <summary>The reason a weekly file of this size is refused, or null.</summary>
    public static string? CheckWeeklyFileSize(long fileBytes, long? largestPreviousFullBytes)
    {
        if (largestPreviousFullBytes is not { } full || full <= 0 || fileBytes <= full * MaxWeeklyFileShare)
        {
            return null;
        }

        return $"The weekly file is {fileBytes:N0} bytes, {fileBytes * 100.0 / full:N0}% of a full file ({full:N0} bytes); a weekly file is normally a few percent. It is probably not a weekly file.";
    }

    /// <summary>True when so many of the sampled, already stored providers differ that the file looks broken.</summary>
    public static bool IsMassChange(long changed, long existing, int floor = MinSampleExisting)
        => existing >= floor && changed > existing * MaxChangedShare;

    /// <summary>True when a deactivation report has set too many deactivations for one month.</summary>
    public static bool IsMassDeactivation(long deactivated, long providers, long floor = DeactivationFloor)
        => deactivated > floor && deactivated > providers * MaxDeactivationShare;

    /// <summary>The byte offsets the sample reads from: the start and evenly spaced places after it, each moved to the start of the next line.</summary>
    internal static IReadOnlyList<long> SampleOffsets(string path, int segments)
    {
        var length = new FileInfo(path).Length;
        var offsets = new List<long>();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        for (var i = 1; i <= segments; i++)
        {
            var target = length * i / (segments + 1);
            if (target <= 0 || target >= length - 1)
            {
                continue;
            }

            stream.Position = target;
            int b;
            while ((b = stream.ReadByte()) >= 0 && b != '\n')
            {
            }

            if (b == '\n' && stream.Position < length && (offsets.Count == 0 || stream.Position > offsets[^1]))
            {
                offsets.Add(stream.Position);
            }
        }

        return offsets;
    }

    /// <summary>The largest full file loaded before, from the run history; null when none was.</summary>
    public static async Task<long?> LargestFullFileBytes(NpgsqlConnection connection, Guid currentRunId, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            "SELECT max(file_size_bytes) FROM public.import_run WHERE file_kind = @full AND status = 2 AND id <> @run",
            connection);
        command.Parameters.AddWithValue("full", (int)ImportFileKindConstants.NppesFull);
        command.Parameters.AddWithValue("run", currentRunId);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The checks that run before an NPPES file is read for real. Returns the reason to refuse, or null. A sample that cannot be read (an odd place in the file) is skipped,
    /// never counted as a change.
    /// </summary>
    internal static async Task<string?> Preflight(
        NpgsqlConnection connection,
        ImportOptions options,
        NppesRowMapper mapper,
        Guid runId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var fileBytes = new FileInfo(options.File).Length;
        var largestFull = await LargestFullFileBytes(connection, runId, cancellationToken);

        if (options.FileKind == ImportFileKindConstants.NppesWeekly)
        {
            return CheckWeeklyFileSize(fileBytes, largestFull);
        }

        if (options.FileKind != ImportFileKindConstants.NppesFull || options.StartOffset > 0 || options.Skip > 0)
        {
            return null; // a resumed slice was checked when it started
        }

        if (CheckFullFileSize(fileBytes, largestFull) is { } tooSmall)
        {
            return tooSmall;
        }

        var sample = new Dictionary<string, string>(SampleSegments * SegmentRows, StringComparer.Ordinal);
        foreach (var offset in SampleOffsets(options.File, SampleSegments))
        {
            var taken = 0;
            foreach (var record in NppesFileReader.Read(options.File, offset))
            {
                if (taken++ >= SegmentRows)
                {
                    break;
                }

                try
                {
                    var provider = mapper.Map(record.Fields);
                    sample[provider.Npi] = provider.SourceHash;
                }
                catch (RowRejectedException)
                {
                    // a record cut in two by the sample's starting point, or a bad row: not evidence either way
                }
            }
        }

        if (sample.Count == 0)
        {
            return null;
        }

        long existing = 0, changed = 0;
        await using var command = new NpgsqlCommand("SELECT npi, source_hash FROM public.provider WHERE npi = ANY(@npis)", connection);
        command.Parameters.AddWithValue("npis", sample.Keys.ToArray());
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                existing++;
                if (!string.Equals(sample[reader.GetString(0)], reader.GetString(1), StringComparison.Ordinal))
                {
                    changed++;
                }
            }
        }

        logger.LogInformation("Mass-change sample: {Existing:N0} stored providers compared, {Changed:N0} differ", existing, changed);
        return IsMassChange(changed, existing, options.MassChangeFloor)
            ? $"{changed:N0} of {existing:N0} sampled providers already in the registry differ from this file ({changed * 100.0 / existing:N0}%). The layout or the encoding probably changed."
            : null;
    }
}
