using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;

namespace Nullref.NpiData.Import;

/// <summary>Settings of one <c>update</c> run (see <c>AGENTS.md</c>).</summary>
public sealed record UpdateOptions
{
    public string PageUrl { get; init; } = NppesDownloadPage.DefaultUrl;

    /// <summary>Where zips are downloaded and unpacked. Cleaned up after each file unless <see cref="KeepFiles"/>.</summary>
    public string WorkDirectory { get; init; } = Path.Combine(Path.GetTempPath(), "nppes-updates");

    /// <summary>Work out and print what would be done, download and change nothing.</summary>
    public bool DryRun { get; init; }

    /// <summary>
    /// When the weekly files on the page do not reach back to the data the database already holds, download and
    /// import the monthly full file (about 1.1 GB zipped, 11 GB unpacked) first. Without this the run stops instead.
    /// </summary>
    public bool AllowFull { get; init; }

    /// <summary>Treat the database as current through this date instead of reading it from the import history.</summary>
    public DateOnly? Since { get; init; }

    public bool SkipDeactivation { get; init; }

    /// <summary>Apply the deactivation report even if one with the same date was already applied.</summary>
    public bool ForceDeactivation { get; init; }

    public bool KeepFiles { get; init; }

    public int BatchSize { get; init; } = 50_000;

    /// <summary>Skip the NPPES mass-change guard for this run (<c>--AcceptMassChange=true</c>), see <see cref="NppesMassChangeGuard"/>.</summary>
    public bool AcceptMassChange { get; init; }
}

/// <summary>What an <c>update</c> run did.</summary>
public sealed record UpdateResult
{
    public DateOnly? AppliedThroughBefore { get; init; }
    public DateOnly? AppliedThroughAfter { get; init; }
    public bool FullImported { get; init; }
    public IReadOnlyList<string> WeeklyApplied { get; init; } = [];
    public bool DeactivationApplied { get; init; }
    public bool NothingToDo { get; init; }

    /// <summary>
    /// The side files (practice locations, other names, endpoints, plan X1) that failed to load. The main file of that zip was already applied and is not
    /// repeated by the next run, so a non-empty list needs the side file loaded by hand (<c>import --Source=...</c>) or the next monthly file; the command exits non-zero.
    /// </summary>
    public IReadOnlyList<string> SideFileFailures { get; init; } = [];
}

/// <summary>The weekly files on the page do not continue from the data in the database; a full import is needed.</summary>
public sealed class UpdateGapException(string message) : Exception(message);

/// <summary>
/// Brings the database up to date from the CMS download page: reads <c>NPI_Files.html</c>, works out which weekly
/// incremental files are newer than the data already imported, downloads and applies them oldest first with the normal
/// importer (a weekly file has the same 330 columns as the full file, and a deactivation is a row with a
/// deactivation date), then applies the monthly deactivation report when a new one is out.
/// </summary>
/// <remarks>
/// "Data already imported" comes from <c>import_run</c>: the latest end date among the successful, complete runs whose
/// file name is <c>npidata_pfile_YYYYMMDD-YYYYMMDD.csv</c> (the full file and every weekly file carry their date range in
/// that name). A failed or stopped-early run does not count, so the next run repeats it. Weekly files must follow each
/// other without a hole; when CMS no longer lists the week right after the database's date, the run stops with
/// <see cref="UpdateGapException"/> rather than skip changes, unless <see cref="UpdateOptions.AllowFull"/> says to load
/// the monthly full file to close the gap.
/// </remarks>
public sealed partial class NppesUpdater(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider, HttpClient http)
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];

    private readonly ILogger _logger = loggerFactory.CreateLogger<NppesUpdater>();

    [GeneratedRegex(@"^npidata_pfile_(?<s>\d{8})-(?<e>\d{8})\.csv$", RegexOptions.IgnoreCase)]
    private static partial Regex DataFileName();

    [GeneratedRegex(@"^(?<k>pl|othername|endpoint)_pfile_\d{8}-\d{8}\.csv$", RegexOptions.IgnoreCase)]
    private static partial Regex SideFileName();

    private readonly List<string> _sideFileFailures = [];

    [GeneratedRegex(@"^NPPES Deactivated NPI Report (?<d>\d{8})\.xlsx$", RegexOptions.IgnoreCase)]
    private static partial Regex DeactivationRunName();

    public async Task<UpdateResult> Run(UpdateOptions options, CancellationToken cancellationToken = default)
    {
        _sideFileFailures.Clear();
        var pageUrl = new Uri(options.PageUrl);
        _logger.LogInformation("Reading {Page}", pageUrl);
        var html = await GetStringWithRetry(pageUrl, cancellationToken);
        var downloads = NppesDownloadPage.Parse(html, pageUrl);
        _logger.LogInformation(
            "The page offers {Weekly} weekly file(s) ({First} to {Last}), deactivation report {Deactivation}, monthly full file {Full}",
            downloads.Weekly.Count,
            downloads.Weekly.Count > 0 ? downloads.Weekly[0].Start.ToString("yyyy-MM-dd") : "-",
            downloads.Weekly.Count > 0 ? downloads.Weekly[^1].End.ToString("yyyy-MM-dd") : "-",
            downloads.Deactivation?.AsOf.ToString("yyyy-MM-dd") ?? "none",
            downloads.Full?.ZipName ?? "none");

        var history = await ReadHistory(cancellationToken);
        var before = options.Since ?? history.AppliedThrough;
        var through = before;
        var fullImported = false;

        var plan = PlanWeekly(downloads.Weekly, through);
        if (plan.Gap is not null || through is null)
        {
            var reason = through is null
                ? "The database has no completed NPPES import yet."
                : plan.Gap!;

            if (!options.AllowFull)
            {
                throw new UpdateGapException(
                    $"{reason} The weekly files cannot bring it up to date. Load the monthly full file first: " +
                    "run again with --AllowFull=true (downloads about 1.1 GB, unpacks to about 11 GB), or import the full CSV by hand " +
                    "(`import --File=<csv>`), or pass --Since=<yyyyMMdd> if you know the data is already current through that date.");
            }

            if (downloads.Full is null)
            {
                throw new NppesPageException("The page has no monthly full file to load.");
            }

            _logger.LogWarning("{Reason} Loading the monthly full file {Zip}.", reason, downloads.Full.ZipName);
            if (options.DryRun)
            {
                _logger.LogInformation("Dry run: would download and import {Zip}, then re-plan the weekly files.", downloads.Full.ZipName);
                return new UpdateResult { AppliedThroughBefore = before, NothingToDo = false };
            }

            await ImportFull(downloads.Full, options, cancellationToken);
            fullImported = true;

            history = await ReadHistory(cancellationToken);
            through = history.AppliedThrough;
            plan = PlanWeekly(downloads.Weekly, through);
            if (plan.Gap is not null || through is null)
            {
                throw new UpdateGapException($"{plan.Gap ?? "No import is recorded."} Even after the full file the weekly files do not continue from it.");
            }
        }

        var applied = new List<string>();
        if (plan.Pending.Count == 0)
        {
            _logger.LogInformation("No weekly file is newer than {Through:yyyy-MM-dd}.", through);
        }

        foreach (var file in plan.Pending)
        {
            if (options.DryRun)
            {
                _logger.LogInformation("Dry run: would apply weekly file {Zip} ({Start:yyyy-MM-dd} to {End:yyyy-MM-dd})", file.ZipName, file.Start, file.End);
                applied.Add(file.ZipName);
                continue;
            }

            await ImportWeekly(file, options, cancellationToken);
            applied.Add(file.ZipName);
            through = file.End;
        }

        var deactivationApplied = false;
        if (downloads.Deactivation is { } report && !options.SkipDeactivation)
        {
            if (!options.ForceDeactivation && history.DeactivationAsOf is { } last && last >= report.AsOf)
            {
                _logger.LogInformation("The deactivation report of {AsOf:yyyy-MM-dd} is already applied.", report.AsOf);
            }
            else if (options.DryRun)
            {
                _logger.LogInformation("Dry run: would apply the deactivation report {Zip} (as of {AsOf:yyyy-MM-dd})", report.ZipName, report.AsOf);
                deactivationApplied = true;
            }
            else
            {
                await ApplyDeactivation(report, options, cancellationToken);
                deactivationApplied = true;
            }
        }

        return new UpdateResult
        {
            AppliedThroughBefore = before,
            AppliedThroughAfter = through,
            FullImported = fullImported,
            WeeklyApplied = applied,
            DeactivationApplied = deactivationApplied,
            NothingToDo = !fullImported && applied.Count == 0 && !deactivationApplied,
            SideFileFailures = [.. _sideFileFailures],
        };
    }

    /// <summary>
    /// The weekly files newer than <paramref name="through"/>, oldest first, and a message when the first of them
    /// starts after the day following <paramref name="through"/> (or any later one starts after its predecessor ends),
    /// that is, when changes in between would be missed.
    /// </summary>
    internal static (IReadOnlyList<WeeklyFileLink> Pending, string? Gap) PlanWeekly(IReadOnlyList<WeeklyFileLink> weekly, DateOnly? through)
    {
        if (through is null)
        {
            return ([], null);
        }

        var pending = weekly.Where(x => x.End > through.Value).OrderBy(x => x.Start).ToList();
        var expectedStart = through.Value.AddDays(1);
        foreach (var file in pending)
        {
            if (file.Start > expectedStart)
            {
                return ([], $"The data runs through {through.Value:yyyy-MM-dd}, but the first weekly file CMS offers for after that starts on {file.Start:yyyy-MM-dd} (nothing covers {expectedStart:yyyy-MM-dd} to {file.Start.AddDays(-1):yyyy-MM-dd}).");
            }

            expectedStart = file.End.AddDays(1);
        }

        return (pending, null);
    }

    private async Task<History> ReadHistory(CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(NppesImporter.AuditUser), options);
        var runs = await context.ImportRun
            .AsNoTracking()
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded
                && (x.FileKind == ImportFileKindConstants.NppesFull || x.FileKind == ImportFileKindConstants.NppesWeekly))
            .Select(x => new { x.FileName, x.Message })
            .ToListAsync(cancellationToken);

        return ComputeHistory(runs.Select(x => (x.FileName, x.Message)));
    }

    internal static History ComputeHistory(IEnumerable<(string FileName, string? Message)> succeededRuns)
    {
        DateOnly? through = null;
        DateOnly? deactivation = null;
        foreach (var (fileName, message) in succeededRuns)
        {
            var data = DataFileName().Match(fileName);
            if (data.Success)
            {
                // "Stopped early" is a --Limit / --MaxSeconds slice: the file was not fully read.
                if (message is not null && message.StartsWith("Stopped early", StringComparison.Ordinal))
                {
                    continue;
                }

                var end = DateOnly.ParseExact(data.Groups["e"].Value, "yyyyMMdd", CultureInfo.InvariantCulture);
                if (through is null || end > through)
                {
                    through = end;
                }

                continue;
            }

            var report = DeactivationRunName().Match(fileName);
            if (report.Success)
            {
                var asOf = DateOnly.ParseExact(report.Groups["d"].Value, "yyyyMMdd", CultureInfo.InvariantCulture);
                if (deactivation is null || asOf > deactivation)
                {
                    deactivation = asOf;
                }
            }
        }

        return new History(through, deactivation);
    }

    internal readonly record struct History(DateOnly? AppliedThrough, DateOnly? DeactivationAsOf);

    private async Task ImportWeekly(WeeklyFileLink file, UpdateOptions options, CancellationToken cancellationToken)
    {
        var folder = NewWorkFolder(options, file.ZipName);
        try
        {
            var csv = await DownloadAndExtract(file.Url, file.ZipName, folder, IsDataFile, cancellationToken);
            _logger.LogInformation("Applying weekly file {Csv}", Path.GetFileName(csv));
            var result = await new NppesImporter(connectionString, loggerFactory, timeProvider).Run(
                new ImportOptions { File = csv, FileKind = ImportFileKindConstants.NppesWeekly, BatchSize = options.BatchSize, AcceptMassChange = options.AcceptMassChange },
                cancellationToken);
            _logger.LogInformation(
                "{Zip}: rows {Rows:N0}, inserted {Inserted:N0}, updated {Updated:N0}, unchanged {Unchanged:N0}, rejected {Rejected:N0}",
                file.ZipName, result.RowsRead, result.Inserted, result.Updated, result.Unchanged, result.Rejected);
            await ImportSideFiles(Path.Combine(folder, file.ZipName), folder, options, cancellationToken);
        }
        finally
        {
            Cleanup(folder, options);
        }
    }

    private async Task ImportFull(FullFileLink file, UpdateOptions options, CancellationToken cancellationToken)
    {
        var folder = NewWorkFolder(options, file.ZipName);
        try
        {
            EnsureFreeSpace(folder, 14L * 1024 * 1024 * 1024);
            var csv = await DownloadAndExtract(file.Url, file.ZipName, folder, IsDataFile, cancellationToken);
            _logger.LogInformation("Importing the full file {Csv}; this takes a while", Path.GetFileName(csv));
            var result = await new NppesImporter(connectionString, loggerFactory, timeProvider).Run(
                new ImportOptions { File = csv, FileKind = ImportFileKindConstants.NppesFull, BatchSize = options.BatchSize, AcceptMassChange = options.AcceptMassChange },
                cancellationToken);
            _logger.LogInformation(
                "{Zip}: rows {Rows:N0}, inserted {Inserted:N0}, updated {Updated:N0}, unchanged {Unchanged:N0}, rejected {Rejected:N0}",
                file.ZipName, result.RowsRead, result.Inserted, result.Updated, result.Unchanged, result.Rejected);
            await ImportSideFiles(Path.Combine(folder, file.ZipName), folder, options, cancellationToken);
        }
        finally
        {
            Cleanup(folder, options);
        }
    }

    /// <summary>
    /// Loads the practice location, other name and endpoint files of a zip right after its main file (plan X1: main file, side files, then geolocation). The monthly
    /// files replace the whole table, a weekly file only the NPIs it lists (<see cref="NppesSideFile"/>). A failure is recorded in
    /// <see cref="UpdateResult.SideFileFailures"/> and does not stop the run: the main file is already committed.
    /// </summary>
    private async Task ImportSideFiles(string zipPath, string folder, UpdateOptions options, CancellationToken cancellationToken)
    {
        var entries = ExtractSideFiles(zipPath, folder);

        foreach (var (path, source) in entries)
        {
            try
            {
                var result = await new Sources.SnapshotImporter(connectionString, loggerFactory, timeProvider).Run(
                    source, new Sources.SnapshotImportOptions { File = path, BatchSize = options.BatchSize }, cancellationToken);
                _logger.LogInformation(
                    "{File}: rows {Rows:N0}, inserted {Inserted:N0}, unmatched {Unmatched:N0}, rejected {Rejected:N0}{Mode}",
                    System.IO.Path.GetFileName(path), result.RowsRead, result.Inserted, result.Unmatched, result.Rejected,
                    source.ReplacesOnlyListedProviders(path) ? " (weekly: only the listed NPIs replaced)" : " (monthly: whole table replaced)");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "The side file {File} failed to load. The main file of this zip is already applied; load this file by hand.", System.IO.Path.GetFileName(path));
                _sideFileFailures.Add(System.IO.Path.GetFileName(path));
            }
        }
    }

    /// <summary>Unpacks the practice location, other name and endpoint files of an NPPES zip into <paramref name="folder"/> (never the header-only <c>_fileheader</c> files) and names their sources.</summary>
    internal static IReadOnlyList<(string Path, Sources.ISnapshotImportSource Source)> ExtractSideFiles(string zipPath, string folder)
    {
        var entries = new List<(string Path, Sources.ISnapshotImportSource Source)>();
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            var match = SideFileName().Match(entry.Name);
            if (!match.Success)
            {
                continue;
            }

            var source = match.Groups["k"].Value.ToLowerInvariant() switch
            {
                "pl" => (Sources.ISnapshotImportSource)Sources.NppesPracticeLocationSource.Instance,
                "othername" => Sources.NppesOtherNameSource.Instance,
                _ => Sources.NppesEndpointSource.Instance,
            };
            var target = System.IO.Path.Combine(folder, entry.Name);
            entry.ExtractToFile(target, overwrite: true);
            entries.Add((target, source));
        }

        return entries;
    }

    private async Task ApplyDeactivation(DeactivationFileLink report, UpdateOptions options, CancellationToken cancellationToken)
    {
        var folder = NewWorkFolder(options, report.ZipName);
        try
        {
            var xlsx = await DownloadAndExtract(
                report.Url,
                report.ZipName,
                folder,
                name => name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase),
                cancellationToken);
            _logger.LogInformation("Applying deactivation report {File}", Path.GetFileName(xlsx));
            var result = await new DeactivationApplier(connectionString, loggerFactory, timeProvider).Run(xlsx, report.AsOf, cancellationToken, options.AcceptMassChange);
            _logger.LogInformation(
                "{Zip}: rows {Rows:N0}, deactivation set on {Updated:N0}, already current {Unchanged:N0}, inserted {Inserted:N0}, rejected {Rejected:N0}",
                report.ZipName, result.RowsRead, result.Updated, result.Unchanged, result.Inserted, result.Rejected);
        }
        finally
        {
            Cleanup(folder, options);
        }
    }

    /// <summary>The main data file of a zip: <c>npidata_pfile_YYYYMMDD-YYYYMMDD.csv</c>, not the <c>_fileheader.csv</c> or the reference files.</summary>
    private static bool IsDataFile(string name) => DataFileName().IsMatch(name);

    private async Task<string> DownloadAndExtract(Uri url, string zipName, string folder, Func<string, bool> wanted, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folder);
        var zipPath = Path.Combine(folder, zipName);
        await DownloadWithRetry(url, zipPath, cancellationToken);

        using var archive = ZipFile.OpenRead(zipPath);
        var entry = archive.Entries.FirstOrDefault(x => wanted(x.Name))
            ?? throw new NppesFormatException($"{zipName} does not contain the expected file ({string.Join(", ", archive.Entries.Select(x => x.Name).Take(8))}). CMS may have changed the package.");
        var target = Path.Combine(folder, entry.Name);
        _logger.LogInformation("Unpacking {Name} ({Size:N0} bytes)", entry.Name, entry.Length);
        entry.ExtractToFile(target, overwrite: true);
        return target;
    }

    private async Task<string> GetStringWithRetry(Uri url, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await http.GetStringAsync(url, cancellationToken);
            }
            catch (HttpRequestException ex) when (attempt < RetryDelays.Length)
            {
                _logger.LogWarning("Reading {Url} failed ({Message}); retrying in {Delay}", url, ex.Message, RetryDelays[attempt]);
                await Task.Delay(RetryDelays[attempt], cancellationToken);
            }
        }
    }

    private async Task DownloadWithRetry(Uri url, string path, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                _logger.LogInformation("Downloading {Url}", url);
                using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var target = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
                {
                    await source.CopyToAsync(target, 1 << 20, cancellationToken);
                }

                var expected = response.Content.Headers.ContentLength;
                var actual = new FileInfo(path).Length;
                if (expected is { } length && length != actual)
                {
                    throw new IOException($"Downloaded {actual:N0} bytes, expected {length:N0}.");
                }

                _logger.LogInformation("Downloaded {Bytes:N0} bytes", actual);
                return;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException && attempt < RetryDelays.Length)
            {
                _logger.LogWarning("Download of {Url} failed ({Message}); retrying in {Delay}", url, ex.Message, RetryDelays[attempt]);
                await Task.Delay(RetryDelays[attempt], cancellationToken);
            }
        }
    }

    private static string NewWorkFolder(UpdateOptions options, string zipName) =>
        Path.Combine(options.WorkDirectory, Path.GetFileNameWithoutExtension(zipName));

    private void Cleanup(string folder, UpdateOptions options)
    {
        if (options.KeepFiles)
        {
            _logger.LogInformation("Keeping downloaded files in {Folder}", folder);
            return;
        }

        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Could not delete {Folder}: {Message}", folder, ex.Message);
        }
    }

    private void EnsureFreeSpace(string folder, long bytes)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!);
            if (drive.AvailableFreeSpace < bytes)
            {
                throw new IOException($"{folder} has {drive.AvailableFreeSpace / (1024 * 1024 * 1024)} GB free; the monthly full file needs about {bytes / (1024 * 1024 * 1024)} GB (zip plus unpacked CSV). Set --WorkDirectory to a bigger drive.");
            }
        }
        catch (ArgumentException)
        {
            // a drive that cannot be inspected: let the download fail by itself if there is no room
        }
    }
}
