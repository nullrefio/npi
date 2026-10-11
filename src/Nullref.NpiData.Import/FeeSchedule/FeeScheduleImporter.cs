using System.Globalization;
using System.IO.Compression;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import.FeeSchedule;

/// <summary>Settings of one <c>import-fee-schedule</c> run.</summary>
public sealed record FeeScheduleOptions
{
    /// <summary>A folder holding the three CMS files, or the <c>rvuYYx.zip</c> download itself.</summary>
    public required string Path { get; init; }

    /// <summary>The fee schedule year (<c>--DataYear</c>); the files do not all state it.</summary>
    public required int Year { get; init; }

    public bool DryRun { get; init; }

    public string? SourceUrl { get; init; }
}

public sealed record FeeScheduleResult(int Localities, int Counties, int Rates, int UnresolvedCounties, int CountyConflicts, int SkippedRows, string? Release, bool Written);

/// <summary>
/// Imports the CMS Medicare Physician Fee Schedule for one year (plan W6): reads the relative value file, the GPCI file and the locality to county file,
/// computes the payment of every payable code in every locality and replaces that year in <c>fee_schedule_*</c> in one transaction. The previous year is
/// kept, older years are dropped. Not keyed by NPI, so there is no matching and no change events. The code descriptions in the CMS file are never read.
/// </summary>
public sealed class FeeScheduleImporter(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    public const string AuditUser = "import";
    public const int MaxErrorsPerRun = 1000;
    private const int YearsKept = 2;

    private readonly ILogger _logger = loggerFactory.CreateLogger<FeeScheduleImporter>();

    public async Task<FeeScheduleResult> Run(FeeScheduleOptions options, CancellationToken cancellationToken = default)
    {
        using var folder = Locate(options.Path);
        var rvuText = new StreamReaderFactory(folder.Rvu);
        var (rvu, skipped, release) = FeeScheduleFiles.ReadRvu(rvuText.Open());
        var gpci = FeeScheduleFiles.ReadGpci(new StreamReaderFactory(folder.Gpci).Open());
        var lines = LocalityCountyResolver.ReadLines(new StreamReaderFactory(folder.Locality).Open());
        var plan = Build(options.Year, rvu, gpci, lines);

        if (plan.Rates.Count == 0)
        {
            throw new FeeScheduleFormatException("No payable code and locality combination was found: the files do not look like a fee schedule release.");
        }

        _logger.LogInformation("Fee schedule {Year}: {Localities} localities, {Counties} counties, {Rates} rates, {Unresolved} county names unresolved", options.Year, plan.Localities.Count, plan.Counties.Count, plan.Rates.Count, plan.Unresolved.Count);
        var result = new FeeScheduleResult(plan.Localities.Count, plan.Counties.Count, plan.Rates.Count, plan.Unresolved.Count, plan.Conflicts, skipped, release, Written: false);
        if (options.DryRun)
        {
            return result;
        }

        var contextOptions = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(AuditUser), contextOptions);
        var run = new ImportRun
        {
            FileName = Path.GetFileName(options.Path.TrimEnd(Path.DirectorySeparatorChar, '/')),
            FileKind = ImportFileKindConstants.CmsPhysicianFeeSchedule,
            FileSizeBytes = folder.TotalBytes,
            StartedTimestamp = timeProvider.GetUtcNow().UtcDateTime,
            Status = ImportRunStatusConstants.Running,
            SourceDataYear = options.Year,
            SourceAsOfDate = ParseRelease(release),
            SourceUrl = options.SourceUrl ?? "https://www.cms.gov/medicare/payment/fee-schedules/physician/pfs-relative-value-files",
        };
        context.ImportRun.Add(run);
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            await using var dataSource = NpgsqlDataSource.Create(connectionString);
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await Stage(connection, plan, cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            var now = timeProvider.GetUtcNow().UtcDateTime;
            await Replace(connection, transaction, options.Year, now, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            run.RowsRead = rvu.Count + skipped;
            run.Inserted = plan.Rates.Count;
            run.Rejected = skipped;
            run.Status = ImportRunStatusConstants.Succeeded;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.Message = $"Fee schedule {options.Year}{(release is null ? string.Empty : $" (CMS release {release})")}: {plan.Localities.Count} localities, {plan.Counties.Count} counties, {plan.Rates.Count} rates; {plan.Unresolved.Count} county names did not resolve; {skipped} rows not payable under the fee schedule were left out.";
            foreach (var message in plan.Unresolved.Take(MaxErrorsPerRun))
            {
                context.ImportRunError.Add(new ImportRunError { ImportRunId = run.Id, RowNumber = 0, Message = message });
            }

            await context.SaveChangesAsync(cancellationToken);
            return result with { Written = true };
        }
        catch (Exception ex)
        {
            context.ChangeTracker.Clear();
            run.Status = ImportRunStatusConstants.Failed;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.Message = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            context.ImportRun.Update(run);
            await context.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>The rows to write. Pure, so it is tested without a database.</summary>
    internal static FeePlan Build(int year, IReadOnlyList<RvuRow> rvu, IReadOnlyList<GpciRow> gpci, IReadOnlyList<LocalityLine> lines)
    {
        var localities = gpci
            .GroupBy(x => (x.CarrierNumber, x.LocalityCode))
            .Select(g => g.First())
            .OrderBy(x => x.State, StringComparer.Ordinal).ThenBy(x => x.LocalityCode, StringComparer.Ordinal)
            .ToList();
        var known = localities.Select(x => (x.CarrierNumber, x.LocalityCode)).ToHashSet();

        var resolved = LocalityCountyResolver.Resolve(lines, CountyDirectory.All);
        var unresolved = resolved.Unresolved.ToList();
        var counties = new List<LocalityCounty>();
        foreach (var county in resolved.Counties)
        {
            if (known.Contains((county.CarrierNumber, county.LocalityCode)))
            {
                counties.Add(county);
            }
            else
            {
                unresolved.Add($"{county.CarrierNumber}/{county.LocalityCode}: locality is in the county file but not in the GPCI file (county {county.CountyFips})");
            }
        }

        var withCounties = counties.Select(x => (x.CarrierNumber, x.LocalityCode)).ToHashSet();
        foreach (var locality in localities.Where(x => !withCounties.Contains((x.CarrierNumber, x.LocalityCode))))
        {
            unresolved.Add($"{locality.CarrierNumber}/{locality.LocalityCode} {locality.Name}: no county resolved");
        }

        var rates = new List<FeeRate>(rvu.Count * localities.Count);
        foreach (var row in rvu)
        {
            foreach (var locality in localities)
            {
                var nonFacility = FeeScheduleCalculator.Amount(row.WorkRvu, row.NonFacilityPeRvu, row.MalpracticeRvu, locality, row.ConversionFactor);
                var facility = FeeScheduleCalculator.Amount(row.WorkRvu, row.FacilityPeRvu, row.MalpracticeRvu, locality, row.ConversionFactor);
                if (nonFacility is null && facility is null)
                {
                    continue;
                }

                rates.Add(new FeeRate(row.HcpcsCode, row.Modifier, locality.CarrierNumber, locality.LocalityCode, nonFacility, facility, row.GlobalDays));
            }
        }

        return new FeePlan(year, localities, counties, rates, unresolved, resolved.Conflicts);
    }

    private static async Task Stage(NpgsqlConnection connection, FeePlan plan, CancellationToken cancellationToken)
    {
        await using (var command = new NpgsqlCommand(
            """
            CREATE SCHEMA IF NOT EXISTS stage;
            DROP TABLE IF EXISTS stage.fee_locality, stage.fee_locality_county, stage.fee_rate;
            CREATE UNLOGGED TABLE stage.fee_locality (carrier_number varchar(5) NOT NULL, locality_code varchar(2) NOT NULL, name varchar(200) NOT NULL, state varchar(2));
            CREATE UNLOGGED TABLE stage.fee_locality_county (carrier_number varchar(5) NOT NULL, locality_code varchar(2) NOT NULL, county_fips varchar(5) NOT NULL);
            CREATE UNLOGGED TABLE stage.fee_rate (hcpcs_code varchar(5) NOT NULL, modifier varchar(2), carrier_number varchar(5) NOT NULL, locality_code varchar(2) NOT NULL, non_facility_amount numeric(18,4), facility_amount numeric(18,4), global_days varchar(3));
            """, connection))
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var writer = await connection.BeginBinaryImportAsync("COPY stage.fee_locality (carrier_number, locality_code, name, state) FROM STDIN (FORMAT BINARY)", cancellationToken))
        {
            foreach (var x in plan.Localities)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(x.CarrierNumber, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.LocalityCode, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.Name.Length > 200 ? x.Name[..200] : x.Name, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.State.Length == 2 ? x.State : null, NpgsqlDbType.Varchar, cancellationToken);
            }

            await writer.CompleteAsync(cancellationToken);
        }

        await using (var writer = await connection.BeginBinaryImportAsync("COPY stage.fee_locality_county (carrier_number, locality_code, county_fips) FROM STDIN (FORMAT BINARY)", cancellationToken))
        {
            foreach (var x in plan.Counties)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(x.CarrierNumber, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.LocalityCode, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.CountyFips, NpgsqlDbType.Varchar, cancellationToken);
            }

            await writer.CompleteAsync(cancellationToken);
        }

        await using (var writer = await connection.BeginBinaryImportAsync("COPY stage.fee_rate (hcpcs_code, modifier, carrier_number, locality_code, non_facility_amount, facility_amount, global_days) FROM STDIN (FORMAT BINARY)", cancellationToken))
        {
            foreach (var x in plan.Rates)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(x.HcpcsCode, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.Modifier, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.CarrierNumber, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.LocalityCode, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(x.NonFacility, NpgsqlDbType.Numeric, cancellationToken);
                await writer.WriteAsync(x.Facility, NpgsqlDbType.Numeric, cancellationToken);
                await writer.WriteAsync(x.GlobalDays, NpgsqlDbType.Varchar, cancellationToken);
            }

            await writer.CompleteAsync(cancellationToken);
        }
    }

    private static async Task Replace(NpgsqlConnection connection, NpgsqlTransaction transaction, int year, DateTime now, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM public.fee_schedule_rate WHERE year = @year;
            DELETE FROM public.fee_schedule_locality_county WHERE year = @year;
            DELETE FROM public.fee_schedule_locality WHERE year = @year;
            INSERT INTO public.fee_schedule_locality (id, year, carrier_number, locality_code, name, state, created_by, created_timestamp, modified_by, modified_timestamp)
                SELECT gen_random_uuid(), @year, s.carrier_number, s.locality_code, s.name, s.state, @by, @now, @by, @now FROM stage.fee_locality s;
            INSERT INTO public.fee_schedule_locality_county (id, year, carrier_number, locality_code, county_fips, created_by, created_timestamp, modified_by, modified_timestamp)
                SELECT gen_random_uuid(), @year, s.carrier_number, s.locality_code, s.county_fips, @by, @now, @by, @now FROM stage.fee_locality_county s;
            INSERT INTO public.fee_schedule_rate (id, year, hcpcs_code, modifier, carrier_number, locality_code, non_facility_amount, facility_amount, global_days, created_by, created_timestamp, modified_by, modified_timestamp)
                SELECT gen_random_uuid(), @year, s.hcpcs_code, s.modifier, s.carrier_number, s.locality_code, s.non_facility_amount, s.facility_amount, s.global_days, @by, @now, @by, @now FROM stage.fee_rate s;
            """;
        await using (var command = new NpgsqlCommand(sql, connection, transaction))
        {
            command.Parameters.AddWithValue("year", year);
            command.Parameters.AddWithValue("by", AuditUser);
            command.Parameters.AddWithValue("now", now);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // Keep the newest years only: the current one and the previous one (for the year-over-year change).
        const string prune = """
            WITH keep AS (SELECT DISTINCT year FROM public.fee_schedule_locality ORDER BY year DESC LIMIT @kept)
            DELETE FROM public.fee_schedule_rate WHERE year NOT IN (SELECT year FROM keep);
            WITH keep AS (SELECT DISTINCT year FROM public.fee_schedule_locality ORDER BY year DESC LIMIT @kept)
            DELETE FROM public.fee_schedule_locality_county WHERE year NOT IN (SELECT year FROM keep);
            WITH keep AS (SELECT DISTINCT year FROM public.fee_schedule_locality ORDER BY year DESC LIMIT @kept)
            DELETE FROM public.fee_schedule_locality WHERE year NOT IN (SELECT year FROM keep);
            """;
        await using var pruning = new NpgsqlCommand(prune, connection, transaction);
        pruning.Parameters.AddWithValue("kept", YearsKept);
        await pruning.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>"12/29/2025" gives that date; anything else gives null.</summary>
    internal static DateTime? ParseRelease(string? release) =>
        DateTime.TryParseExact(release, ["M/d/yyyy", "MM/dd/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) ? date : null;

    /// <summary>Finds the three files in a folder (searched below it too) or in a zip, which is unpacked to a temporary folder holding only those three.</summary>
    internal static FeeFiles Locate(string path)
    {
        if (Directory.Exists(path))
        {
            return Find(path, temp: null);
        }

        if (File.Exists(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var temp = Path.Combine(Path.GetTempPath(), "npi-pfs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            using var archive = ZipFile.OpenRead(path);
            // Entries are written under names this code chooses, never under the archive's own path.
            foreach (var entry in archive.Entries)
            {
                var name = entry.Name;
                if (!name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || !IsWanted(name))
                {
                    continue;
                }

                entry.ExtractToFile(Path.Combine(temp, Path.GetFileName(name)), overwrite: true);
            }

            return Find(temp, temp);
        }

        throw new FileNotFoundException($"'{path}' is neither a folder nor a .zip file.");
    }

    private static bool IsWanted(string name)
    {
        var upper = name.ToUpperInvariant();
        return upper.StartsWith("PPRRVU", StringComparison.Ordinal) || upper.StartsWith("GPCI", StringComparison.Ordinal) || upper.Contains("LOCCO", StringComparison.Ordinal);
    }

    private static FeeFiles Find(string folder, string? temp)
    {
        var csv = Directory.EnumerateFiles(folder, "*.csv", SearchOption.AllDirectories).ToList();
        string One(Func<string, bool> match, string what)
        {
            var found = csv.Where(x => match(Path.GetFileName(x).ToUpperInvariant())).ToList();
            return found.Count switch
            {
                1 => found[0],
                0 => throw new FileNotFoundException($"The {what} file was not found in '{folder}'."),
                _ => throw new InvalidOperationException($"More than one {what} file in '{folder}': {string.Join(", ", found.Select(Path.GetFileName))}."),
            };
        }

        // The non-QPP relative value file carries the conversion factor for clinicians who are not qualifying APM participants; the QPP file is skipped.
        var rvuCandidates = csv.Where(x => Path.GetFileName(x).StartsWith("PPRRVU", StringComparison.OrdinalIgnoreCase)).ToList();
        var nonQpp = rvuCandidates.Where(x => !Path.GetFileName(x).Contains("_QPP", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(x).Contains("nonQPP", StringComparison.OrdinalIgnoreCase)).ToList();
        if (nonQpp.Count != 1)
        {
            throw new FileNotFoundException($"Expected exactly one PPRRVU*.csv (the non-QPP file) in '{folder}', found {nonQpp.Count}.");
        }

        var gpci = One(x => x.StartsWith("GPCI", StringComparison.Ordinal), "GPCI");
        var locality = One(x => x.Contains("LOCCO", StringComparison.Ordinal), "locality county (LOCCO)");
        var total = new[] { nonQpp[0], gpci, locality }.Sum(x => new FileInfo(x).Length);
        return new FeeFiles(nonQpp[0], gpci, locality, total, temp);
    }
}

/// <summary>The three located files; disposing removes the temporary folder of an unpacked zip.</summary>
internal sealed record FeeFiles(string Rvu, string Gpci, string Locality, long TotalBytes, string? Temp) : IDisposable
{
    public void Dispose()
    {
        if (Temp is not null && Directory.Exists(Temp))
        {
            Directory.Delete(Temp, recursive: true);
        }
    }
}

internal sealed record FeeRate(string HcpcsCode, string? Modifier, string CarrierNumber, string LocalityCode, decimal? NonFacility, decimal? Facility, string? GlobalDays);

internal sealed record FeePlan(int Year, IReadOnlyList<GpciRow> Localities, IReadOnlyList<LocalityCounty> Counties, IReadOnlyList<FeeRate> Rates, IReadOnlyList<string> Unresolved, int Conflicts);

/// <summary>Opens a CMS CSV: Windows-1252 text, so the few accented characters survive.</summary>
internal readonly struct StreamReaderFactory(string path)
{
    public StreamReader Open() => new(path, System.Text.Encoding.Latin1, detectEncodingFromByteOrderMarks: true);
}
