using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import;

/// <summary>What applying one deactivation report did.</summary>
public sealed record DeactivationResult(long RowsRead, int Updated, int Unchanged, int Inserted, int Rejected);

/// <summary>
/// Applies the monthly NPI deactivation report. The report lists every NPI deactivated as of its date, with the date.
/// For each NPI:
/// <list type="bullet">
/// <item>already in <c>provider</c>: <c>deactivation_date</c> is set when it is empty or older than the report's date,
/// unless the provider was reactivated on or after that date. Nothing else in the row changes.</item>
/// <item>not in <c>provider</c>: a deactivated-only row is inserted (NPI and date, nothing else), exactly as the full
/// file represents a deactivated NPI.</item>
/// </list>
/// Safe to run again: a second run finds every date already set. Recorded as an <c>import_run</c> like any import.
/// </summary>
public sealed class DeactivationApplier(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    private const int BatchSize = 50_000;

    /// <summary>The number of deactivations below which the mass-change guard never stops a report (tests lower it).</summary>
    internal long MassDeactivationFloor { get; init; } = NppesMassChangeGuard.DeactivationFloor;

    private readonly ILogger _logger = loggerFactory.CreateLogger<DeactivationApplier>();

    /// <summary>The name stored in <c>import_run.file_name</c>; the updater reads it back to know which report was applied last.</summary>
    public static string RunFileName(DateOnly asOf) => $"NPPES Deactivated NPI Report {asOf:yyyyMMdd}.xlsx";

    public async Task<DeactivationResult> Run(string xlsxPath, DateOnly asOf, CancellationToken cancellationToken = default, bool acceptMassChange = false)
    {
        var stopwatch = Stopwatch.StartNew();
        var contextOptions = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(NppesImporter.AuditUser), contextOptions);
        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var stale = await context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Running).ToListAsync(cancellationToken);
        foreach (var x in stale)
        {
            x.Status = ImportRunStatusConstants.Failed;
            x.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            x.Message = "The importer stopped without finishing this run.";
        }

        // Recorded as a weekly-kind run so "data current as of" (latest successful provider run) moves with it; the
        // file name tells it apart from the CSV runs. See Import/AGENTS.md.
        var run = new ImportRun
        {
            FileName = RunFileName(asOf),
            FileKind = ImportFileKindConstants.NppesWeekly,
            FileSizeBytes = new FileInfo(xlsxPath).Length,
            StartedTimestamp = timeProvider.GetUtcNow().UtcDateTime,
            Status = ImportRunStatusConstants.Running,
        };
        context.ImportRun.Add(run);
        await context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Deactivation run {RunId} started for {File}", run.Id, run.FileName);

        var writeChanges = await ChangeBaseline.HasFinishedFullLoad(connection, run.Id, cancellationToken);

        // The guard needs a baseline, like the change feed: the first load of a database has nothing to compare with.
        var guardProviders = !acceptMassChange && writeChanges ? (await BatchMerger.CountProviders(connection, cancellationToken)).Total : 0L;

        long rowsRead = 0;
        int updated = 0, unchanged = 0, inserted = 0, rejected = 0, errorsKept = 0;
        var errors = new List<ImportRunError>();
        var batch = new Dictionary<string, DateTime>(BatchSize, StringComparer.Ordinal);
        var header = NppesHeader.Resolve(NppesColumns.Expected);
        var mapper = new NppesRowMapper(header);

        void Reject(long row, string? npi, string message)
        {
            rejected++;
            if (errorsKept < NppesImporter.MaxErrorsPerRun)
            {
                errorsKept++;
                errors.Add(new ImportRunError { ImportRunId = run.Id, RowNumber = (int)Math.Min(row, int.MaxValue), Npi = npi, Message = message });
            }
        }

        async Task Flush()
        {
            var result = await ApplyBatch(connection, batch, mapper, header, run.Id, writeChanges, cancellationToken);
            updated += result.Updated;
            unchanged += result.Unchanged;
            inserted += result.Inserted;
            run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
            run.Updated = updated;
            run.Unchanged = unchanged;
            run.Inserted = inserted;
            run.Rejected = rejected;
            context.ImportRunError.AddRange(errors);
            errors.Clear();
            await context.SaveChangesAsync(cancellationToken);
            batch.Clear();
            if (guardProviders > 0 && NppesMassChangeGuard.IsMassDeactivation(updated, guardProviders, MassDeactivationFloor))
            {
                throw new MassChangeException(
                    $"This report would set {updated:N0} or more deactivations, more than {NppesMassChangeGuard.MaxDeactivationShare:P0} of the {guardProviders:N0} providers, which looks like a broken report. "
                    + $"The run stopped after {rowsRead:N0} rows; the batches already applied stay applied (each is its own transaction), and the rest was not read. If the report is right, run again with --AcceptMassChange=true.");
            }

            _logger.LogInformation("Rows {Rows:N0}: deactivation set on {Updated:N0}, already current {Unchanged:N0}, inserted {Inserted:N0}, rejected {Rejected:N0} ({Seconds:N0}s)", rowsRead, updated, unchanged, inserted, rejected, stopwatch.Elapsed.TotalSeconds);
        }

        try
        {
            foreach (var row in DeactivationReportReader.Read(xlsxPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowsRead++;

                var npi = Normalizer.Clean(row.Npi);
                if (npi is null || npi.Length != 10 || !npi.All(char.IsAsciiDigit))
                {
                    Reject(row.Row, npi?.Length <= 10 ? npi : null, $"'{npi}' is not a 10 digit NPI.");
                    continue;
                }

                DateTime? date;
                try
                {
                    date = Normalizer.ParseDate(row.Date);
                }
                catch (FormatException ex)
                {
                    Reject(row.Row, npi, ex.Message);
                    continue;
                }

                if (date is null)
                {
                    Reject(row.Row, npi, "The deactivation date is empty.");
                    continue;
                }

                // The same NPI twice: the later date wins.
                if (!batch.TryGetValue(npi, out var earlier) || date.Value > earlier)
                {
                    batch[npi] = date.Value;
                }

                if (batch.Count >= BatchSize)
                {
                    await Flush();
                }
            }

            if (batch.Count > 0)
            {
                await Flush();
            }

            var counts = await BatchMerger.CountProviders(connection, cancellationToken);
            run.TotalProviders = counts.Total;
            run.IndividualCount = counts.Individuals;
            run.OrganizationCount = counts.Organizations;
            run.Status = ImportRunStatusConstants.Succeeded;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
            run.Rejected = rejected;
            context.ImportRunError.AddRange(errors);
            await context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Deactivation report applied in {Seconds:N0}s", stopwatch.Elapsed.TotalSeconds);
            return new DeactivationResult(rowsRead, updated, unchanged, inserted, rejected);
        }
        catch (Exception ex)
        {
            try
            {
                context.ChangeTracker.Clear();
                run.Status = ImportRunStatusConstants.Failed;
                run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
                run.Message = ex.Message;
                context.ImportRun.Update(run);
                await context.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not record the failure of run {RunId}", run.Id);
            }

            throw;
        }
    }

    private async Task<BatchOutcome> ApplyBatch(
        NpgsqlConnection connection,
        Dictionary<string, DateTime> batch,
        NppesRowMapper mapper,
        NppesHeader header,
        Guid runId,
        bool writeChanges,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var missing = new List<(string Npi, DateTime Date)>();
        int updated;

        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            // provider.npi uses the non-deterministic ci_collation, which PostgreSQL cannot hash-join, so the batch
            // table carries the same collation and is analyzed so the planner walks the unique npi index from the
            // small side (same reasoning as BatchMerger).
            await Execute(connection, $"""CREATE TEMP TABLE deactivation_batch (npi varchar(10) COLLATE "{DatabaseConstantValues.CollationName}" NOT NULL, deactivation_date timestamptz NOT NULL) ON COMMIT DROP""", cancellationToken);

            await using (var writer = await connection.BeginBinaryImportAsync("COPY deactivation_batch (npi, deactivation_date) FROM STDIN (FORMAT BINARY)", cancellationToken))
            {
                foreach (var (npi, date) in batch)
                {
                    await writer.StartRowAsync(cancellationToken);
                    await writer.WriteAsync(npi, NpgsqlDbType.Varchar, cancellationToken);
                    await writer.WriteAsync(DateTime.SpecifyKind(date, DateTimeKind.Utc), NpgsqlDbType.TimestampTz, cancellationToken);
                }

                await writer.CompleteAsync(cancellationToken);
            }

            await Execute(connection, "ANALYZE deactivation_batch", cancellationToken);

            if (writeChanges)
            {
                await ChangeDetection.Run(connection, transaction, ChangeDetection.DeactivationReportSql, runId, now, NppesImporter.AuditUser, cancellationToken);
            }

            await using (var update = new NpgsqlCommand("""
                UPDATE public.provider p
                SET deactivation_date = d.deactivation_date,
                    last_import_run_id = @run,
                    modified_by = @by,
                    modified_timestamp = @now
                FROM deactivation_batch d
                WHERE p.npi = d.npi
                  AND (p.deactivation_date IS NULL OR p.deactivation_date < d.deactivation_date)
                  AND (p.reactivation_date IS NULL OR p.reactivation_date < d.deactivation_date)
                """, connection, transaction))
            {
                update.CommandTimeout = ImportDb.CommandTimeoutSeconds;
                update.Parameters.AddWithValue("run", NpgsqlDbType.Uuid, runId);
                update.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, NppesImporter.AuditUser);
                update.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, now);
                updated = await update.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var find = new NpgsqlCommand("""
                SELECT d.npi, d.deactivation_date
                FROM deactivation_batch d
                WHERE NOT EXISTS (SELECT 1 FROM public.provider p WHERE p.npi = d.npi)
                """, connection, transaction))
            {
                find.CommandTimeout = ImportDb.CommandTimeoutSeconds;
                await using var reader = await find.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    missing.Add((reader.GetString(0), reader.GetDateTime(1)));
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }

        var inserted = 0;
        if (missing.Count > 0)
        {
            // An NPI the database has never seen, deactivated: store it the way the full file does, as a row with
            // only the NPI and the deactivation date. Built through the normal row mapper so the hash matches.
            var providers = new List<NppesProvider>(missing.Count);
            foreach (var (npi, date) in missing)
            {
                var fields = new string[header.ColumnCount];
                Array.Fill(fields, string.Empty);
                fields[header[NppesColumns.Npi]] = npi;
                fields[header[NppesColumns.DeactivationDate]] = date.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture);
                providers.Add(mapper.Map(fields));
            }

            var merged = await BatchMerger.Merge(connection, providers, new BatchContext(runId, now, NppesImporter.AuditUser, writeChanges), cancellationToken);
            inserted = merged.Inserted;
        }

        return new BatchOutcome(updated, batch.Count - updated - missing.Count, inserted);
    }

    private static async Task<int> Execute(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.CommandTimeout = ImportDb.CommandTimeoutSeconds;
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private readonly record struct BatchOutcome(int Updated, int Unchanged, int Inserted);
}
