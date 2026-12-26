using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes <c>provider_signal</c> (plan executive release, V1.4): dated facts about active individual providers for the recruiter filters. One row per provider with
/// at least one signal: the states on the NPPES license fields, the latest state board license issued in a state other than the practice state, how many organizations the
/// provider bills Medicare through, the largest group listed in Doctors and Clinicians, and the Medicare volume percentile within primary taxonomy and practice state.
/// <b>Facts, not predictions:</b> nothing combines the signals into a score. The license match is done here in C#, in batches, with
/// <see cref="NpiNormalization.LicenseNumberNormalized(string?, string?, int)"/> (the rule the bulk verify uses), only for states whose board file is loaded, so there is no SQL copy
/// of the normalization. Runs after the loads that feed it (after <see cref="BillingOrganizations"/>) and on demand (<c>recompute-signals</c>); the table is replaced in one transaction.
/// </summary>
internal static class ProviderSignals
{
    /// <summary>A volume percentile is stored only for a primary taxonomy and state with at least this many providers that have a count.</summary>
    internal const int MinPercentileGroupSize = 5;

    internal const int LicenseBatchSize = 5000;

    internal static async Task<int> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        async Task Run(string sql, Action<NpgsqlParameterCollection>? parameters = null)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            parameters?.Invoke(command.Parameters);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await Run("DELETE FROM public.provider_signal");

        // The population: active individuals, with practice state and primary taxonomy. COLLATE "C" on the text columns: they use a non-deterministic collation.
        await Run(
            """
            CREATE TEMP TABLE sig_base ON COMMIT DROP AS
            SELECT p.id, upper(btrim(p.practice_state)) COLLATE "C" AS st, t.taxonomy_code COLLATE "C" AS code
            FROM public.provider p
            LEFT JOIN LATERAL (
                SELECT y.taxonomy_code FROM public.provider_taxonomy y
                WHERE y.provider_id = p.id AND y.is_primary ORDER BY y.taxonomy_code COLLATE "C" LIMIT 1) t ON true
            WHERE p.entity_type = @individual
              AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)
            """,
            p => p.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual));
        await Run("CREATE UNIQUE INDEX ON sig_base (id)");

        await Run("CREATE TEMP TABLE lic_match (provider_id uuid NOT NULL, st varchar(2) COLLATE \"C\" NOT NULL, issue_date timestamptz NOT NULL) ON COMMIT DROP");
        await MatchLicenses(connection, transaction, cancellationToken);

        await Run(
            """
            CREATE TEMP TABLE sig_pct ON COMMIT DROP AS
            SELECT id, pct FROM (
                SELECT b.id,
                       least(floor(percent_rank() OVER (PARTITION BY b.code, b.st ORDER BY s.medicare_services) * 100), 99)::smallint AS pct,
                       count(*) OVER (PARTITION BY b.code, b.st) AS n
                FROM sig_base b
                JOIN public.provider_practice_summary s ON s.provider_id = b.id
                WHERE b.code IS NOT NULL AND b.st IS NOT NULL AND s.medicare_services IS NOT NULL
            ) x
            WHERE n >= @minGroup
            """,
            p => p.AddWithValue("minGroup", NpgsqlDbType.Integer, MinPercentileGroupSize));

        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO public.provider_signal
                (id, provider_id, license_state_count, latest_out_of_state_license_issue_date, latest_out_of_state_license_state, billing_organization_count,
                 largest_group_size, medicare_volume_percentile, computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), b.id, coalesce(l.n, 0)::smallint, o.issue_date, o.st, coalesce(bo.n, 0)::smallint, g.size, pc.pct, @run, @now, @by, @now, @by, @now
            FROM sig_base b
            LEFT JOIN (
                SELECT provider_id, count(DISTINCT license_state_code COLLATE "C")::int AS n
                FROM public.provider_taxonomy
                WHERE license_state_code IS NOT NULL AND btrim(license_state_code) <> ''
                GROUP BY provider_id) l ON l.provider_id = b.id
            LEFT JOIN (
                SELECT DISTINCT ON (m.provider_id) m.provider_id, m.issue_date, m.st
                FROM lic_match m JOIN sig_base x ON x.id = m.provider_id
                WHERE x.st IS NOT NULL AND m.st <> x.st
                ORDER BY m.provider_id, m.issue_date DESC, m.st) o ON o.provider_id = b.id
            LEFT JOIN (SELECT provider_id, count(*)::int AS n FROM public.provider_billing_organization GROUP BY provider_id) bo ON bo.provider_id = b.id
            LEFT JOIN (SELECT provider_id, max(group_member_count) AS size FROM public.provider_group_affiliation WHERE group_member_count IS NOT NULL GROUP BY provider_id) g ON g.provider_id = b.id
            LEFT JOIN sig_pct pc ON pc.id = b.id
            WHERE l.n > 0 OR o.issue_date IS NOT NULL OR bo.n > 0 OR g.size IS NOT NULL OR pc.pct IS NOT NULL
            """,
            connection,
            transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        insert.Parameters.AddWithValue("run", NpgsqlDbType.Uuid, (object?)triggeredByRunId ?? DBNull.Value);
        insert.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, utcNow);
        insert.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, NppesImporter.AuditUser);
        var rows = await insert.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }

    /// <summary>
    /// Matches the NPPES taxonomy licenses of the population to the state board licenses of every state whose board file is loaded, in batches, and records the issue date
    /// of each match in <c>lic_match</c>. Several board rows with the same normalized number (a license renewed under a new row) give the latest issue date.
    /// </summary>
    private static async Task MatchLicenses(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken cancellationToken)
    {
        var states = new List<string>();
        await using (var read = new NpgsqlCommand("SELECT DISTINCT state_code COLLATE \"C\" FROM public.state_license", connection, transaction))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                states.Add(reader.GetString(0));
            }
        }

        foreach (var state in states)
        {
            var after = Guid.Empty;
            while (true)
            {
                var ids = new List<Guid>();
                var providers = new List<Guid>();
                var normalized = new List<string>();
                await using (var batch = new NpgsqlCommand(
                    """
                    SELECT t.id, t.provider_id, t.license_number
                    FROM public.provider_taxonomy t
                    JOIN sig_base b ON b.id = t.provider_id
                    WHERE t.license_state_code = @state AND t.license_number IS NOT NULL AND t.id > @after
                    ORDER BY t.id
                    LIMIT @size
                    """,
                    connection,
                    transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
                {
                    batch.Parameters.AddWithValue("state", NpgsqlDbType.Varchar, state);
                    batch.Parameters.AddWithValue("after", NpgsqlDbType.Uuid, after);
                    batch.Parameters.AddWithValue("size", NpgsqlDbType.Integer, LicenseBatchSize);
                    await using var reader = await batch.ExecuteReaderAsync(cancellationToken);
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var key = NpiNormalization.LicenseNumberNormalized(state, reader.GetString(2));
                        ids.Add(reader.GetGuid(0));
                        if (key is not null)
                        {
                            providers.Add(reader.GetGuid(1));
                            normalized.Add(key);
                        }
                    }
                }

                if (ids.Count == 0)
                {
                    break;
                }

                after = ids[^1];
                if (normalized.Count == 0)
                {
                    continue;
                }

                var issued = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
                await using (var boards = new NpgsqlCommand(
                    """
                    SELECT license_number_normalized, max(issue_date)
                    FROM public.state_license
                    WHERE state_code = @state AND issue_date IS NOT NULL AND license_number_normalized = ANY(@keys)
                    GROUP BY license_number_normalized
                    """,
                    connection,
                    transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
                {
                    boards.Parameters.AddWithValue("state", NpgsqlDbType.Varchar, state);
                    boards.Parameters.AddWithValue("keys", NpgsqlDbType.Array | NpgsqlDbType.Varchar, normalized.Distinct().ToArray());
                    await using var reader = await boards.ExecuteReaderAsync(cancellationToken);
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        issued[reader.GetString(0)] = reader.GetDateTime(1);
                    }
                }

                var matchedProviders = new List<Guid>();
                var matchedDates = new List<DateTime>();
                for (var i = 0; i < providers.Count; i++)
                {
                    if (issued.TryGetValue(normalized[i], out var date))
                    {
                        matchedProviders.Add(providers[i]);
                        matchedDates.Add(DateTime.SpecifyKind(date, DateTimeKind.Utc));
                    }
                }

                if (matchedProviders.Count > 0)
                {
                    await using var insert = new NpgsqlCommand(
                        "INSERT INTO lic_match (provider_id, st, issue_date) SELECT p, @state, d FROM unnest(@providers, @dates) AS u(p, d)", connection, transaction);
                    insert.Parameters.AddWithValue("state", NpgsqlDbType.Varchar, state);
                    insert.Parameters.AddWithValue("providers", NpgsqlDbType.Array | NpgsqlDbType.Uuid, matchedProviders.ToArray());
                    insert.Parameters.AddWithValue("dates", NpgsqlDbType.Array | NpgsqlDbType.TimestampTz, matchedDates.ToArray());
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }
            }
        }
    }
}
