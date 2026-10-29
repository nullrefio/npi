using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import.Sources;

/// <summary>Settings of one enrichment <c>import</c> run.</summary>
public sealed record SnapshotImportOptions
{
    public required string File { get; init; }

    /// <summary>Stop after this many data rows. The tables then hold only those rows, and the run says so.</summary>
    public long? Limit { get; init; }

    /// <summary>Parse, map and count every row but do not touch the database.</summary>
    public bool DryRun { get; init; }

    /// <summary>Stage rows written per <c>COPY</c>.</summary>
    public int BatchSize { get; init; } = 100_000;

    /// <summary>The date the publisher states for the file (<c>--AsOf=yyyy-MM-dd</c>).</summary>
    public DateTime? SourceAsOfDate { get; init; }

    /// <summary>The data year of a yearly dataset (<c>--DataYear=2024</c>).</summary>
    public int? SourceDataYear { get; init; }

    /// <summary>Overrides the source's default URL (<c>--SourceUrl=...</c>).</summary>
    public string? SourceUrl { get; init; }

    /// <summary>
    /// Let a run through that writes change events for more than 5% of its matched providers (<c>--AcceptMassChange=true</c>). Without it
    /// such a run fails before commit and the snapshot is left as it was: that many changes at once usually means a broken file, not a busy week.
    /// </summary>
    public bool AcceptMassChange { get; init; }

    /// <summary>A run writing fewer events than this is never held back by the guard, so a tiny source is not refused over one change.</summary>
    public int MassChangeFloor { get; init; } = SnapshotImporter.DefaultMassChangeFloor;
}

/// <summary>The outcome of an enrichment import.</summary>
public sealed record SnapshotImportResult
{
    public long RowsRead { get; init; }
    public int Inserted { get; init; }
    public int Unmatched { get; init; }
    public int Rejected { get; init; }
    public bool Finished { get; init; }
    public IReadOnlyDictionary<string, long> StageCounts { get; init; } = new Dictionary<string, long>();
    public IReadOnlyDictionary<string, int> Truncations { get; init; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, long> Counters { get; init; } = new Dictionary<string, long>();
}

/// <summary>
/// Imports an enrichment source as a whole snapshot (plan E1.2): stream and map the file into <c>stage.*</c>, resolve NPIs
/// to <c>provider.id</c>, then in <b>one transaction</b> run the source's merge statements, which delete the source's rows
/// and insert the new ones. A failure before the commit leaves the previous snapshot untouched. A row whose NPI is not in
/// <c>provider</c> is skipped and counted as <see cref="ImportRun.Unmatched"/>: NPPES stays the spine.
/// </summary>
public sealed class SnapshotImporter(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    public const string AuditUser = "import";
    public const int MaxErrorsPerRun = 1000;

    public const int DefaultMassChangeFloor = 100;

    private readonly ILogger _logger = loggerFactory.CreateLogger<SnapshotImporter>();

    public async Task<SnapshotImportResult> Run(ISnapshotImportSource source, SnapshotImportOptions options, CancellationToken cancellationToken = default)
    {
        if (source.RequiresDataYear && options.SourceDataYear is null && !options.DryRun)
        {
            throw new SourceFormatException($"{source.Name} needs --DataYear=yyyy: the file does not state which year it covers.");
        }

        var header = CsvSourceReader.ReadHeader(options.File, source);
        var stats = new SourceStats();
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

            await MarkStaleRunsFailed(context, source.Kind, cancellationToken);
            run = new ImportRun
            {
                FileName = Path.GetFileName(options.File),
                FileKind = source.Kind,
                FileSizeBytes = new FileInfo(options.File).Length,
                StartedTimestamp = timeProvider.GetUtcNow().UtcDateTime,
                Status = ImportRunStatusConstants.Running,
                SourceAsOfDate = options.SourceAsOfDate,
                SourceDataYear = options.SourceDataYear,
                SourceUrl = Truncate(options.SourceUrl ?? source.DefaultSourceUrl, ImportRun.MaxLengthValues.SourceUrl),
            };
            context.ImportRun.Add(run);
            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Import run {RunId} started for {Source} from {File}", run.Id, source.Name, run.FileName);
        }

        long rowsRead = 0;
        var rejected = 0;
        var errorsKept = 0;
        var errors = new List<ImportRunError>();
        var finished = true;

        void Reject(long row, string? npi, string message)
        {
            rejected++;
            if (errorsKept < MaxErrorsPerRun && run is not null)
            {
                errorsKept++;
                errors.Add(new ImportRunError
                {
                    ImportRunId = run.Id,
                    RowNumber = (int)Math.Min(row, int.MaxValue),
                    Npi = npi is { Length: <= ImportRunError.MaxLengthValues.Npi } ? npi : null,
                    Message = message.Length > ImportRunError.MaxLengthValues.Message ? message[..ImportRunError.MaxLengthValues.Message] : message,
                });
            }
        }

        try
        {
            if (connection is not null)
            {
                await PrepareStageTables(connection, source, cancellationToken);
            }

            var sink = new BufferedStageSink(source.StageTables, connection, options.BatchSize);

            foreach (var record in CsvSourceReader.Read(options.File, source))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rowsRead++;

                var scope = new RowScope(sink);
                try
                {
                    if (!header.AcceptsRowLength(record.Fields.Length))
                    {
                        throw new RowRejectedException($"The row has {record.Fields.Length} columns, expected {header.ColumnCount}.");
                    }

                    source.MapRow(new SourceRow(record.Row, record.Fields, header, stats), scope);
                    scope.Commit();
                }
                catch (RowRejectedException ex)
                {
                    Reject(record.Row, ex.Npi, ex.Message);
                }

                if (sink.NeedsFlush)
                {
                    await sink.Flush(cancellationToken);
                    await SaveProgress(context, run, rowsRead, rejected, errors, cancellationToken);
                    _logger.LogInformation("Rows {Rows:N0}, rejected {Rejected:N0} ({Seconds:N0}s)", rowsRead, rejected, stopwatch.Elapsed.TotalSeconds);
                }

                if (options.Limit is { } limit && rowsRead >= limit)
                {
                    finished = false;
                    break;
                }
            }

            source.Complete(sink, stats);
            await sink.Flush(cancellationToken);

            var inserted = 0;
            var unmatched = 0;
            if (run is not null && context is not null && connection is not null)
            {
                foreach (var (name, sql) in source.CounterQueries)
                {
                    await using var counter = new NpgsqlCommand(sql, connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
                    stats.Count(name, Convert.ToInt64(await counter.ExecuteScalarAsync(cancellationToken)));
                }

                // The first finished load of a source is its baseline and writes no events; neither does a --Limit slice, which holds only part of the file.
                var writeChanges = options.Limit is null && await ChangeBaseline.HasPreviousLoad(connection, source.Kind, run.Id, cancellationToken);
                (inserted, unmatched) = await Merge(connection, source, run.Id, writeChanges, options, cancellationToken);

                // The county of a ZIP and a county's population change the supply per county, so a full load of either refreshes it.
                if (options.Limit is null && source.Kind is ImportFileKindConstants.CensusAcs or ImportFileKindConstants.CensusZctaCounty)
                {
                    var supplyRows = await AreaSupply.Recompute(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
                    _logger.LogInformation("Recomputed the provider supply per county: {Rows:N0} row(s)", supplyRows);
                    if (source.Kind is ImportFileKindConstants.CensusZctaCounty)
                    {
                        var (cities, areaRows) = await LandingPlaces.Recompute(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
                        _logger.LogInformation("Recomputed the landing pages: {Cities:N0} city page(s), {Rows:N0} specialty row(s)", cities, areaRows);
                    }
                }

                // The billing organizations come from the PPEF reassignments and the enrollments they resolve through; the market table reads the county of a ZIP,
                // the graduation years of Doctors and Clinicians and the billing organizations.
                if (options.Limit is null && source.Kind is ImportFileKindConstants.CmsPpefReassignment or ImportFileKindConstants.CmsPublicEnrollment)
                {
                    await DerivedTables.RecomputeBillingAndMarket(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                }
                else if (options.Limit is null && source.Kind is ImportFileKindConstants.CmsClinicians or ImportFileKindConstants.CensusZctaCounty)
                {
                    await DerivedTables.RecomputeMarket(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                    if (source.Kind is ImportFileKindConstants.CmsClinicians)
                    {
                        await DerivedTables.RecomputeSignals(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                    }
                }
                else if (options.Limit is null && source.Kind is ImportFileKindConstants.CmsUtilizationByProvider or ImportFileKindConstants.StateBoardTx or ImportFileKindConstants.StateBoardCa or ImportFileKindConstants.StateBoardWa or ImportFileKindConstants.StateBoardDe)
                {
                    // the volume percentile reads the practice summary and the license signal reads the board files
                    await DerivedTables.RecomputeSignals(connection, run.Id, timeProvider.GetUtcNow().UtcDateTime, _logger, cancellationToken);
                }

                run.Status = ImportRunStatusConstants.Succeeded;
                run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
                run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
                run.Inserted = inserted;
                run.Unmatched = unmatched;
                run.Rejected = rejected;
                var counters = stats.Counters.Count == 0 ? null : "Counters: " + string.Join("; ", stats.Counters.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"{x.Key}={x.Value}"));
                run.Message = Truncate(finished ? counters : $"Stopped early after {rowsRead} rows (--Limit); the tables hold only those rows." + (counters is null ? null : " " + counters), 2000);
                context.ImportRunError.AddRange(errors);
                await context.SaveChangesAsync(cancellationToken);
            }

            _logger.LogInformation("Import finished in {Seconds:N0}s: rows {Rows:N0}, inserted {Inserted:N0}, unmatched {Unmatched:N0}, rejected {Rejected:N0}", stopwatch.Elapsed.TotalSeconds, rowsRead, inserted, unmatched, rejected);
            return new SnapshotImportResult
            {
                RowsRead = rowsRead,
                Inserted = inserted,
                Unmatched = unmatched,
                Rejected = rejected,
                Finished = finished,
                StageCounts = new Dictionary<string, long>(sink.Counts),
                Truncations = new Dictionary<string, int>(stats.Truncations),
                Counters = new Dictionary<string, long>(stats.Counters),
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

    private static async Task PrepareStageTables(NpgsqlConnection connection, ISnapshotImportSource source, CancellationToken cancellationToken)
    {
        await Execute(connection, "CREATE SCHEMA IF NOT EXISTS stage", null, cancellationToken);
        foreach (var table in source.StageTables)
        {
            await Execute(connection, table.DropSql, null, cancellationToken);
            await Execute(connection, table.CreateSql, null, cancellationToken);
        }
    }

    /// <summary>The one transaction: npi_map, unmatched count, then the source's statements. Returns inserted and unmatched.</summary>
    private async Task<(int Inserted, int Unmatched)> Merge(NpgsqlConnection connection, ISnapshotImportSource source, Guid runId, bool writeChanges, SnapshotImportOptions options, CancellationToken cancellationToken)
    {
        // Fresh statistics on the stage tables keep the planner on index nested loops into the 9.5M row provider table.
        foreach (var table in source.StageTables)
        {
            await Execute(connection, $"ANALYZE {table.QualifiedName}", null, cancellationToken);
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var now = timeProvider.GetUtcNow().UtcDateTime;
        void Parameters(NpgsqlCommand command)
        {
            command.Parameters.AddWithValue("run_id", NpgsqlTypes.NpgsqlDbType.Uuid, runId);
            command.Parameters.AddWithValue("now", NpgsqlTypes.NpgsqlDbType.TimestampTz, now);
            command.Parameters.AddWithValue("by", NpgsqlTypes.NpgsqlDbType.Varchar, AuditUser);
            command.Parameters.AddWithValue("partial", NpgsqlTypes.NpgsqlDbType.Boolean, source.ReplacesOnlyListedProviders(options.File));
        }

        var unmatched = 0;
        if (source.MatchTable is { } matchTable)
        {
            // npi uses the non-deterministic ci_collation, which PostgreSQL cannot hash-join: the stage side is "C" and is
            // cast explicitly, so the join probes the unique provider(npi) index from the small side (see Import/AGENTS.md).
            await Execute(connection, $"""
                CREATE TEMP TABLE npi_map ON COMMIT DROP AS
                SELECT s.npi, p.id AS provider_id
                FROM (SELECT DISTINCT npi FROM stage.{matchTable} WHERE npi IS NOT NULL) s
                JOIN public.provider p ON p.npi = s.npi COLLATE ci_collation
                """, null, cancellationToken);
            await Execute(connection, "CREATE UNIQUE INDEX ix_npi_map_npi ON npi_map (npi)", null, cancellationToken);
            await Execute(connection, "ANALYZE npi_map", null, cancellationToken);
            await using var count = new NpgsqlCommand($"SELECT count(*) FROM stage.{matchTable} s WHERE NOT EXISTS (SELECT 1 FROM npi_map m WHERE m.npi = s.npi)", connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            unmatched = (int)Math.Min(Convert.ToInt64(await count.ExecuteScalarAsync(cancellationToken)), int.MaxValue);
        }

        if (writeChanges && SnapshotChangeDetection.For(source.Kind) is { Count: > 0 } eventStatements)
        {
            var events = 0;
            foreach (var statement in eventStatements)
            {
                await using var command = new NpgsqlCommand(statement, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
                Parameters(command);
                events += await command.ExecuteNonQueryAsync(cancellationToken);
            }

            if (!options.AcceptMassChange && events > options.MassChangeFloor)
            {
                await using var matched = new NpgsqlCommand("SELECT count(*) FROM npi_map", connection, transaction);
                var providers = Convert.ToInt64(await matched.ExecuteScalarAsync(cancellationToken));
                if (events * 20 > providers)
                {
                    // Throwing disposes the transaction unfinished: the events and the snapshot both roll back.
                    throw new InvalidOperationException($"{source.Name}: this file would write {events:N0} change events for {providers:N0} matched providers, which looks like a broken file. Nothing was changed. If the change is real, run again with --AcceptMassChange=true.");
                }
            }

            _logger.LogInformation("{Events:N0} change event(s) written", events);
        }

        var inserted = 0;
        foreach (var statement in source.MergeStatements)
        {
            await using var command = new NpgsqlCommand(statement, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            Parameters(command);
            var rows = await command.ExecuteNonQueryAsync(cancellationToken);
            if (statement.TrimStart().StartsWith("INSERT", StringComparison.OrdinalIgnoreCase))
            {
                inserted += rows;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return (inserted, unmatched);
    }

    private static async Task Execute(NpgsqlConnection connection, string sql, Action<NpgsqlCommand>? parameters, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        parameters?.Invoke(command);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task SaveProgress(DataContext? context, ImportRun? run, long rowsRead, int rejected, List<ImportRunError> errors, CancellationToken cancellationToken)
    {
        if (context is null || run is null)
        {
            return;
        }

        run.RowsRead = (int)Math.Min(rowsRead, int.MaxValue);
        run.Rejected = rejected;
        context.ImportRunError.AddRange(errors);
        errors.Clear();
        await context.SaveChangesAsync(cancellationToken);
    }

    private async Task MarkStaleRunsFailed(DataContext context, ImportFileKindConstants kind, CancellationToken cancellationToken)
    {
        var stale = await context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Running && x.FileKind == kind).ToListAsync(cancellationToken);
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

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;
}
