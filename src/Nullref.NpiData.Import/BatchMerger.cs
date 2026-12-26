using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>What one merge batch did.</summary>
internal readonly record struct MergeResult(int Inserted, int Updated, int Unchanged);

/// <summary>How many providers the database holds, in total and by kind. Stored on the finished <c>ImportRun</c>.</summary>
internal readonly record struct ProviderCounts(int Total, int Individuals, int Organizations);

/// <summary>
/// Loads one batch into the staging tables with binary <c>COPY</c>, then merges it into <c>provider</c> and
/// <c>provider_taxonomy</c> with set-based SQL, all in one transaction. A new NPI is inserted; a known NPI whose
/// <c>source_hash</c> differs is updated; one whose hash matches is left alone. The taxonomy slots of every new
/// or changed provider are deleted and re-inserted.
/// </summary>
/// <remarks>
/// <c>npi</c> uses the non-deterministic <c>ci_collation</c>, which PostgreSQL cannot hash-join. Joins that touch
/// <c>public.provider</c> are therefore index nested loops from the small side, and joins between batch tables
/// compare under <c>COLLATE "C"</c> so they can hash. NPIs are digits only, so both collations agree.
/// </remarks>
internal static class BatchMerger
{
    private static readonly string ProviderColumnList = string.Join(", ", StageColumns.Provider.Select(x => x.Name));
    private static readonly string StageColumnList = string.Join(", ", StageColumns.Provider.Select(x => "s." + x.Name));
    private static readonly string UpdateSetList = string.Join(", ", StageColumns.Updatable.Select(x => $"{x} = s.{x}"));

    private const string CreateChangedSql = """
        CREATE TEMP TABLE batch_changed ON COMMIT DROP AS
        SELECT s.npi, (p.id IS NULL) AS is_new
        FROM stage.provider s
        LEFT JOIN public.provider p ON p.npi = s.npi
        WHERE p.id IS NULL OR p.source_hash COLLATE "C" <> s.source_hash COLLATE "C"
        """;

    private static readonly string InsertSql = $"""
        INSERT INTO public.provider ({ProviderColumnList})
        SELECT {StageColumnList}
        FROM stage.provider s
        JOIN batch_changed c ON c.npi COLLATE "C" = s.npi COLLATE "C"
        WHERE c.is_new
        """;

    private static readonly string UpdateSql = $"""
        UPDATE public.provider p SET {UpdateSetList}
        FROM stage.provider s
        JOIN batch_changed c ON c.npi COLLATE "C" = s.npi COLLATE "C" AND NOT c.is_new
        WHERE p.npi = s.npi
        """;

    private const string DeleteTaxonomiesSql = """
        DELETE FROM public.provider_taxonomy t
        USING batch_changed c, public.provider p
        WHERE NOT c.is_new AND p.npi = c.npi AND t.provider_id = p.id
        """;

    private const string InsertTaxonomiesSql = """
        INSERT INTO public.provider_taxonomy
            (id, provider_id, slot, taxonomy_code, license_number, license_state_code, is_primary,
             created_by, created_timestamp, modified_by, modified_timestamp)
        SELECT gen_random_uuid(), p.id, st.slot, st.taxonomy_code, st.license_number, st.license_state_code, st.is_primary,
               @by, @now, @by, @now
        FROM stage.provider_taxonomy st
        JOIN batch_changed c ON c.npi COLLATE "C" = st.npi COLLATE "C"
        JOIN public.provider p ON p.npi = c.npi
        """;

    /// <summary>
    /// Asks the database which providers of the batch it already holds with the same <c>source_hash</c> and returns only
    /// the rest (new NPIs and changed rows). Only the NPIs go up and only NPI + hash come back, so an unchanged batch costs
    /// a few hundred KB instead of the full rows going through <c>COPY</c>. The hash is computed here by
    /// <see cref="SourceHasher"/>, the same value the merge compares, so the outcome equals the server-side comparison.
    /// </summary>
    public static async Task<(List<NppesProvider> ToSend, int Skipped)> FilterUnchanged(NpgsqlConnection connection, IReadOnlyCollection<NppesProvider> batch, CancellationToken cancellationToken)
    {
        if (batch.Count == 0)
        {
            return ([], 0);
        }

        var stored = new Dictionary<string, string>(batch.Count, StringComparer.Ordinal);
        await using (var command = new NpgsqlCommand("SELECT npi, source_hash FROM public.provider WHERE npi = ANY(@npis)", connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
        {
            command.Parameters.AddWithValue("npis", batch.Select(x => x.Npi).ToArray());
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                stored[reader.GetString(0)] = reader.GetString(1);
            }
        }

        var toSend = batch.Where(x => !stored.TryGetValue(x.Npi, out var hash) || !string.Equals(hash, x.SourceHash, StringComparison.Ordinal)).ToList();
        return (toSend, batch.Count - toSend.Count);
    }

    public static async Task<MergeResult> Merge(NpgsqlConnection connection, IReadOnlyCollection<NppesProvider> batch, BatchContext context, CancellationToken cancellationToken)
    {
        if (batch.Count == 0)
        {
            return default;
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await Execute(connection, "TRUNCATE stage.provider, stage.provider_taxonomy", cancellationToken);
        await CopyProviders(connection, batch, context, cancellationToken);
        await CopyTaxonomies(connection, batch, cancellationToken);

        // Fresh statistics on the batch tables keep the planner on index nested loops into the 9.5M row
        // provider table (an empty-stats guess can pick a merge join over the whole index instead).
        await Execute(connection, "ANALYZE stage.provider", cancellationToken);
        await Execute(connection, CreateChangedSql, cancellationToken);
        await Execute(connection, "ANALYZE batch_changed", cancellationToken);
        if (context.WriteChanges)
        {
            // Compare old against staged values before the update overwrites them.
            await ChangeDetection.Run(connection, transaction, ChangeDetection.NppesDiffSql, context.RunId, context.Now, context.User, cancellationToken);
            foreach (var sql in ChangeDetection.NppesEventsSql)
            {
                await ChangeDetection.Run(connection, transaction, sql, context.RunId, context.Now, context.User, cancellationToken);
            }
        }

        var inserted = await Execute(connection, InsertSql, cancellationToken);
        if (context.WriteChanges)
        {
            await ChangeDetection.Run(connection, transaction, ChangeDetection.NppesNewProviderSql, context.RunId, context.Now, context.User, cancellationToken);
        }


        var updated = await Execute(connection, UpdateSql, cancellationToken);
        await Execute(connection, DeleteTaxonomiesSql, cancellationToken);

        await using (var command = new NpgsqlCommand(InsertTaxonomiesSql, connection, transaction))
        {
            command.CommandTimeout = ImportDb.CommandTimeoutSeconds;
            command.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, context.User);
            command.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, context.Now);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new MergeResult(inserted, updated, batch.Count - inserted - updated);
    }

    /// <summary>Refreshes planner statistics after a complete load, so the first API queries are planned well.</summary>
    public static async Task AnalyzeTables(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await Execute(connection, "ANALYZE public.provider", cancellationToken);
        await Execute(connection, "ANALYZE public.provider_taxonomy", cancellationToken);
    }

    /// <summary>
    /// One pass over <c>provider</c> for the figures the website shows without counting per request: the size of
    /// the registry and the split by entity type (1 and 2).
    /// </summary>
    public static async Task<ProviderCounts> CountProviders(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT count(*),
                   count(*) FILTER (WHERE entity_type = 1),
                   count(*) FILTER (WHERE entity_type = 2)
            FROM public.provider
            """;
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new ProviderCounts(
            (int)Math.Min(reader.GetInt64(0), int.MaxValue),
            (int)Math.Min(reader.GetInt64(1), int.MaxValue),
            (int)Math.Min(reader.GetInt64(2), int.MaxValue));
    }

    private static async Task<int> Execute(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.CommandTimeout = ImportDb.CommandTimeoutSeconds;
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task CopyProviders(NpgsqlConnection connection, IReadOnlyCollection<NppesProvider> batch, BatchContext context, CancellationToken cancellationToken)
    {
        var sql = $"COPY stage.provider ({ProviderColumnList}) FROM STDIN (FORMAT BINARY)";
        await using var writer = await connection.BeginBinaryImportAsync(sql, cancellationToken);
        foreach (var provider in batch)
        {
            await writer.StartRowAsync(cancellationToken);
            foreach (var column in StageColumns.Provider)
            {
                var value = column.Get(provider, context);
                if (value is null)
                {
                    await writer.WriteNullAsync(cancellationToken);
                }
                else
                {
                    await writer.WriteAsync(value, column.Type, cancellationToken);
                }
            }
        }

        await writer.CompleteAsync(cancellationToken);
    }

    private static async Task CopyTaxonomies(NpgsqlConnection connection, IReadOnlyCollection<NppesProvider> batch, CancellationToken cancellationToken)
    {
        const string sql = "COPY stage.provider_taxonomy (npi, slot, taxonomy_code, license_number, license_state_code, is_primary) FROM STDIN (FORMAT BINARY)";
        await using var writer = await connection.BeginBinaryImportAsync(sql, cancellationToken);
        foreach (var provider in batch)
        {
            foreach (var slot in provider.Taxonomies)
            {
                await writer.StartRowAsync(cancellationToken);
                await writer.WriteAsync(provider.Npi, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(slot.Slot, NpgsqlDbType.Integer, cancellationToken);
                await writer.WriteAsync(slot.TaxonomyCode, NpgsqlDbType.Varchar, cancellationToken);
                if (slot.LicenseNumber is null) await writer.WriteNullAsync(cancellationToken); else await writer.WriteAsync(slot.LicenseNumber, NpgsqlDbType.Varchar, cancellationToken);
                if (slot.LicenseStateCode is null) await writer.WriteNullAsync(cancellationToken); else await writer.WriteAsync(slot.LicenseStateCode, NpgsqlDbType.Varchar, cancellationToken);
                await writer.WriteAsync(slot.IsPrimary, NpgsqlDbType.Boolean, cancellationToken);
            }
        }

        await writer.CompleteAsync(cancellationToken);
    }
}
