using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import;

/// <summary>
/// Imports an NPPES file: stream, clean, batch, merge (see <see cref="BatchMerger"/>), and keep an
/// <see cref="ImportRun"/> row up to date so the website can say when the data is current.
/// </summary>
public sealed class NppesImporter(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    public const string AuditUser = "import";
    public const int MaxErrorsPerRun = 1000;

    private readonly ILogger _logger = loggerFactory.CreateLogger<NppesImporter>();

    public async Task<ImportResult> Run(ImportOptions options, CancellationToken cancellationToken = default)
    {
        var header = NppesFileReader.ReadHeader(options.File);
        var mapper = new NppesRowMapper(header);
        var stopwatch = Stopwatch.StartNew();

        ImportRun? run = null;
        DataContext? context = null;
        NpgsqlDataSource? dataSource = null;
        NpgsqlConnection? connection = null;

        if (!options.DryRun)
        {
            var contextOptions = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
            context = new DataContext(new ContextStartup(AuditUser), contextOptions);
            dataSource = NpgsqlDataSource.Create(connectionString);
            connection = await dataSource.OpenConnectionAsync(cancellationToken);

            await MarkStaleRunsFailed(context, cancellationToken);
            run = new ImportRun
            {
                FileName = Path.GetFileName(options.File),
                FileKind = options.FileKind,
                FileSizeBytes = new FileInfo(options.File).Length,
                StartedTimestamp = timeProvider.GetUtcNow().UtcDateTime,
                Status = ImportRunStatusConstants.Running,
            };
            context.ImportRun.Add(run);
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Import run {RunId} started for {File} from offset {Offset}", run.Id, run.FileName, options.StartOffset);
            if (options.Skip > 0)
            {
                _logger.LogInformation("Skipping the first {Skip:N0} records of the file before loading (they are read, not loaded)", options.Skip);
            }
        }

        // The first full load is the baseline and writes no change events (plan W3.1).
        var writeChanges = connection is not null && run is not null && await ChangeBaseline.HasFinishedFullLoad(connection, run.Id, cancellationToken);

        long rowsRead = 0;
        int inserted = 0, updated = 0, unchanged = 0, rejected = 0, errorsKept = 0;
        var errors = new List<ImportRunError>();
        var batch = new Dictionary<string, (long Row, NppesProvider Provider)>(options.BatchSize, StringComparer.Ordinal);
        var nextOffset = options.StartOffset;
        var nextRow = options.StartRow;
        var finished = true;

        void Reject(long row, string? npi, string message)
        {
            rejected++;
            if (errorsKept < MaxErrorsPerRun && run is not null)
            {
                errorsKept++;
                errors.Add(new ImportRunError { ImportRunId = run.Id, RowNumber = (int)Math.Min(row, int.MaxValue), Npi = npi, Message = message.Length > ImportRunError.MaxLengthValues.Message ? message[..ImportRunError.MaxLengthValues.Message] : message });
            }
        }

        var skipUnchanged = options.SkipUnchangedBeforeSending;
        async Task Flush()
        {
            if (run is not null && context is not null && connection is not null)
            {
                var providers = batch.Values.Select(x => x.Provider).ToList();
                var skipped = 0;
                if (skipUnchanged)
                {
                    try
                    {
                        (providers, skipped) = await BatchMerger.FilterUnchanged(connection, providers, cancellationToken);
                    }
                    catch (NpgsqlException ex)
                    {
                        // The check is only an optimization: if it cannot run, send everything (the merge compares hashes anyway).
                        _logger.LogWarning(ex, "The unchanged-row check failed; sending whole batches from now on");
                        skipUnchanged = false;
                        providers = batch.Values.Select(x => x.Provider).ToList();
                        skipped = 0;
                    }
                }

                var result = await BatchMerger.Merge(
                    connection,
                    providers,
                    new BatchContext(run.Id, timeProvider.GetUtcNow().UtcDateTime, AuditUser, writeChanges),
                    cancellationToken);
                inserted += result.Inserted;
                updated += result.Updated;
                unchanged += result.Unchanged + skipped;

                run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
                run.Inserted += result.Inserted;
                run.Updated += result.Updated;
                run.Unchanged += result.Unchanged + skipped;
                run.Rejected = rejected;
                context.ImportRunError.AddRange(errors);
                errors.Clear();
                await context.SaveChangesAsync(cancellationToken);
            }
            else
            {
                unchanged += batch.Count;
            }

            batch.Clear();
            _logger.LogInformation("Rows {Rows:N0}: inserted {Inserted:N0}, updated {Updated:N0}, unchanged {Unchanged:N0}, rejected {Rejected:N0} ({Seconds:N0}s)", rowsRead, inserted, updated, unchanged, rejected, stopwatch.Elapsed.TotalSeconds);
        }

        try
        {
            if (!options.AcceptMassChange && writeChanges && connection is not null && run is not null
                && await NppesMassChangeGuard.Preflight(connection, options, mapper, run.Id, _logger, cancellationToken) is { } refusal)
            {
                // Nothing has been written yet: the run is recorded as failed with the reason, and the alert fires from the command.
                throw new MassChangeException($"{refusal} Nothing was changed. If the file is right, run again with --AcceptMassChange=true.");
            }

            foreach (var record in NppesFileReader.Read(options.File, options.StartOffset, options.StartRow, options.Skip))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowsRead++;
                nextOffset = record.NextOffset;
                nextRow = record.Row;

                try
                {
                    var provider = mapper.Map(record.Fields);
                    if (batch.TryGetValue(provider.Npi, out var earlier))
                    {
                        Reject(earlier.Row, provider.Npi, $"NPI {provider.Npi} appears again at row {record.Row}; the later row wins.");
                    }

                    batch[provider.Npi] = (record.Row, provider);
                }
                catch (RowRejectedException ex)
                {
                    Reject(record.Row, ex.Npi, ex.Message);
                }

                var limitReached = options.Limit is { } limit && rowsRead >= limit;
                if (batch.Count >= options.BatchSize || (limitReached && batch.Count > 0))
                {
                    await Flush();
                }

                if (limitReached)
                {
                    finished = false;
                    break;
                }

                if (options.MaxSeconds is { } max && batch.Count == 0 && stopwatch.Elapsed.TotalSeconds >= max)
                {
                    finished = false;
                    break;
                }
            }

            if (batch.Count > 0)
            {
                await Flush();
            }

            if (finished && connection is not null)
            {
                if (!options.DryRun)
                {
                    // Built after the load, not before: see ProviderIndexes. Before ANALYZE so the expression statistics are gathered too.
                    await ProviderIndexes.Ensure(connection, _logger, cancellationToken);
                }

                await BatchMerger.AnalyzeTables(connection, cancellationToken);
                var pruned = await ChangePruning.Prune(connection, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
                if (pruned > 0)
                {
                    _logger.LogInformation("Pruned {Pruned:N0} change event(s) older than {Months} months", pruned, ChangePruning.RetentionMonths);
                }

                if (!options.DryRun)
                {
                    var supplyRows = await AreaSupply.Recompute(connection, run?.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
                    _logger.LogInformation("Recomputed the provider supply per county: {Rows:N0} row(s)", supplyRows);
                    var (cities, areaRows) = await LandingPlaces.Recompute(connection, run?.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
                    _logger.LogInformation("Recomputed the landing pages: {Cities:N0} city page(s), {Rows:N0} specialty row(s)", cities, areaRows);
                    await DerivedTables.RecomputeRegistrations(connection, run?.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                    await DerivedTables.RecomputeBillingAndMarket(connection, run?.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                }
            }

            if (run is not null && context is not null && connection is not null)
            {
                var counts = await BatchMerger.CountProviders(connection, cancellationToken);
                run.TotalProviders = counts.Total;
                run.IndividualCount = counts.Individuals;
                run.OrganizationCount = counts.Organizations;
            }

            if (run is not null && context is not null)
            {
                run.Status = ImportRunStatusConstants.Succeeded;
                run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
                run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
                run.Rejected = rejected;
                run.Message = finished ? null : $"Stopped early at byte offset {nextOffset} (row {nextRow}).";
                context.ImportRunError.AddRange(errors);
                await context.SaveChangesAsync(cancellationToken);
            }

            _logger.LogInformation("Import finished in {Seconds:N0}s", stopwatch.Elapsed.TotalSeconds);
            return new ImportResult
            {
                RowsRead = rowsRead,
                Inserted = inserted,
                Updated = updated,
                Unchanged = unchanged,
                Rejected = rejected,
                Finished = finished,
                NextOffset = nextOffset,
                NextRow = nextRow,
                Truncations = new Dictionary<string, int>(mapper.Truncations),
            };
        }
        catch (Exception ex)
        {
            if (run is not null && context is not null)
            {
                await TryMarkFailed(context, run, ex);
            }

            throw;
        }
        finally
        {
            if (connection is not null) await connection.DisposeAsync();
            if (dataSource is not null) await dataSource.DisposeAsync();
            if (context is not null) await context.DisposeAsync();
        }
    }

    private async Task MarkStaleRunsFailed(DataContext context, CancellationToken cancellationToken)
    {
        var stale = await context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Running).ToListAsync(cancellationToken);
        foreach (var x in stale)
        {
            x.Status = ImportRunStatusConstants.Failed;
            x.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            x.Message = "The importer stopped without finishing this run.";
            _logger.LogWarning("Marked stale run {RunId} as failed", x.Id);
        }

        if (stale.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task TryMarkFailed(DataContext context, ImportRun run, Exception ex)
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
    }
}
