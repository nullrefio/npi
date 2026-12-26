using Microsoft.Extensions.Logging;
using Npgsql;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;
using Nullref.NpiData.Infrastructure.Geolocation;

namespace Nullref.NpiData.Import;

/// <summary>Settings of one <c>import --Source=NullrefGeolocation</c> run.</summary>
public sealed record ZipGeoOptions
{
    /// <summary>Re-resolve every ZIP (<c>--RefreshAll=true</c>), for when the gateway's data changed.</summary>
    public bool RefreshAll { get; init; }

    /// <summary>Unresolved ZIPs are tried again once their entry is this old.</summary>
    public int RetryUnresolvedAfterDays { get; init; } = 90;

    /// <summary>ZIPs resolved and saved per batch.</summary>
    public int BatchSize { get; init; } = 500;

    /// <summary>Stop after this many ZIPs (<c>--Limit=N</c>), for a trial.</summary>
    public int? Limit { get; init; }

    /// <summary>List the ZIPs that would be resolved without calling the gateway or writing.</summary>
    public bool DryRun { get; init; }
}

/// <summary>The outcome of a geolocation run.</summary>
public sealed record ZipGeoResult
{
    public int Candidates { get; init; }
    public int Inserted { get; init; }
    public int Updated { get; init; }
    public int NotFound { get; init; }
    public int Unavailable { get; init; }
}

/// <summary>
/// Fills <c>zip_geo</c> (plan E6.1): the distinct practice ZIPs of <c>provider</c> that are not cached yet, plus unresolved ones older than
/// 90 days (or all of them with <c>--RefreshAll</c>), resolved through <see cref="IZipGeolocationService"/> in batches. A ZIP the gateway
/// does not know is stored as unresolved (not retried every run); a ZIP the gateway could not answer for (down, timeout) is <b>not</b>
/// stored, so the next run tries it again, and is recorded as an <see cref="ImportRunError"/>. Runs after each NPPES import; it is a cache fill,
/// not a snapshot replace.
/// </summary>
public sealed class ZipGeoImporter(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider, IZipGeolocationService geolocation)
{
    public const string AuditUser = "import";
    public const int MaxErrorsPerRun = 1000;

    private readonly ILogger _logger = loggerFactory.CreateLogger<ZipGeoImporter>();

    public async Task<ZipGeoResult> Run(ZipGeoOptions options, CancellationToken cancellationToken = default)
    {
        var contextOptions = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(AuditUser), contextOptions);
        await using var dataSource = NpgsqlDataSource.Create(connectionString);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var zips = await SelectCandidates(dataSource, options, now, cancellationToken);
        if (options.Limit is { } limit && zips.Count > limit)
        {
            zips = zips.Take(limit).ToList();
        }

        _logger.LogInformation("{Count:N0} ZIP code(s) to resolve{Refresh}", zips.Count, options.RefreshAll ? " (refresh all)" : string.Empty);
        if (options.DryRun)
        {
            return new ZipGeoResult { Candidates = zips.Count };
        }

        var stale = await context.ImportRun.Where(x => x.Status == ImportRunStatusConstants.Running && x.FileKind == ImportFileKindConstants.NullrefGeolocation).ToListAsync(cancellationToken);
        foreach (var x in stale)
        {
            x.Status = ImportRunStatusConstants.Failed;
            x.FinishedTimestamp = now;
            x.Message = "The importer stopped without finishing this run.";
        }

        var run = new ImportRun
        {
            FileName = "zip-geolocation",
            FileKind = ImportFileKindConstants.NullrefGeolocation,
            StartedTimestamp = now,
            Status = ImportRunStatusConstants.Running,
            SourceAsOfDate = now.Date,
        };
        context.ImportRun.Add(run);
        await context.SaveChangesAsync(cancellationToken);

        int inserted = 0, updated = 0, notFound = 0, unavailable = 0, processed = 0;
        try
        {
            foreach (var batch in zips.Chunk(Math.Max(1, options.BatchSize)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var results = await geolocation.Resolve(batch, cancellationToken);
                var existing = await context.ZipGeo.Where(x => batch.Contains(x.Zip5)).ToDictionaryAsync(x => x.Zip5, cancellationToken);
                var stamp = timeProvider.GetUtcNow().UtcDateTime;

                foreach (var result in results)
                {
                    processed++;
                    if (result.Outcome == ZipLookupOutcome.Unavailable)
                    {
                        unavailable++;
                        if (unavailable <= MaxErrorsPerRun)
                        {
                            context.ImportRunError.Add(new ImportRunError { ImportRunId = run.Id, RowNumber = processed, Message = $"ZIP {result.Zip5}: gateway unavailable ({result.Error})" });
                        }

                        continue;
                    }

                    var resolved = result.Outcome == ZipLookupOutcome.Resolved;
                    if (!resolved)
                    {
                        notFound++;
                    }

                    if (!existing.TryGetValue(result.Zip5, out var row))
                    {
                        row = new ZipGeo { Zip5 = result.Zip5 };
                        context.ZipGeo.Add(row);
                        inserted++;
                    }
                    else
                    {
                        updated++;
                    }

                    row.IsResolved = resolved;
                    row.Latitude = resolved ? result.Latitude : null;
                    row.Longitude = resolved ? result.Longitude : null;
                    row.StateCode = resolved ? Truncate(result.StateCode?.ToUpperInvariant(), ZipGeo.MaxLengthValues.StateCode) : null;
                    row.ResolvedTimestamp = stamp;
                }

                run.RowsRead = processed;
                run.Inserted = inserted;
                run.Updated = updated;
                run.Rejected = notFound + unavailable;
                await context.SaveChangesAsync(cancellationToken);
                context.ChangeTracker.Clear();
                context.ImportRun.Update(run);
                _logger.LogInformation("Resolved {Done:N0} of {Total:N0} ZIPs (not found {NotFound:N0}, unavailable {Unavailable:N0})", processed, zips.Count, notFound, unavailable);
            }

            run.Status = ImportRunStatusConstants.Succeeded;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.Message = $"{zips.Count} candidate ZIPs; {inserted} new, {updated} refreshed, {notFound} unknown to the gateway (stored as unresolved), {unavailable} not answered (retried next run).";
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            try
            {
                context.ChangeTracker.Clear();
                run.Status = ImportRunStatusConstants.Failed;
                run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
                run.Message = Truncate(ex.Message, 2000);
                context.ImportRun.Update(run);
                await context.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception inner)
            {
                _logger.LogError(inner, "Could not record the failure of run {RunId}", run.Id);
            }

            throw;
        }

        return new ZipGeoResult { Candidates = zips.Count, Inserted = inserted, Updated = updated, NotFound = notFound, Unavailable = unavailable };
    }

    private static async Task<List<string>> SelectCandidates(NpgsqlDataSource dataSource, ZipGeoOptions options, DateTime now, CancellationToken cancellationToken)
    {
        // Practice ZIPs only (mailing ones only if E6.2 needs them). zip_geo.zip5 and the provider column are both plain varchar.
        var sql = options.RefreshAll
            ? "SELECT DISTINCT p.practice_postal_code5 FROM public.provider p WHERE p.practice_postal_code5 IS NOT NULL AND length(p.practice_postal_code5) = 5 "
              + "UNION SELECT z.zip5 FROM public.zip_geo z ORDER BY 1"
            : "SELECT d.zip5 FROM (SELECT DISTINCT p.practice_postal_code5 AS zip5 FROM public.provider p WHERE p.practice_postal_code5 IS NOT NULL AND length(p.practice_postal_code5) = 5) d "
              + "LEFT JOIN public.zip_geo z ON z.zip5 = d.zip5 WHERE z.id IS NULL OR (NOT z.is_resolved AND z.resolved_timestamp < @cutoff) ORDER BY 1";
        await using var command = dataSource.CreateCommand(sql);
        command.CommandTimeout = ImportDb.CommandTimeoutSeconds;
        if (!options.RefreshAll)
        {
            command.Parameters.AddWithValue("cutoff", NpgsqlTypes.NpgsqlDbType.TimestampTz, now.AddDays(-options.RetryUnresolvedAfterDays));
        }

        var zips = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            zips.Add(reader.GetString(0));
        }

        return zips;
    }

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;
}
