using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes <c>registration_month</c> (plan executive phase 1, G1): NPIs enumerated per month for the last <see cref="Months"/> months (the compute month and the
/// 119 before it), by entity type, current primary taxonomy and practice state. <b>NPIs deactivated since are counted</b>: the registration happened either way. An
/// empty taxonomy code is all specialties and an empty state is the whole country (foreign addresses included); a provider with no primary taxonomy counts only in
/// the all-specialty rows, and a provider outside the US states and territories only in the national rows. Runs with the landing tables (<c>recompute-landing</c>);
/// the whole table is replaced in one transaction.
/// </summary>
internal static class RegistrationMonths
{
    internal const int Months = 120;

    /// <summary>The first day (UTC) of the oldest month kept.</summary>
    internal static DateTime FirstMonth(DateTime now) => new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(Months - 1));

    internal static async Task<int> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        var from = FirstMonth(utcNow);
        var to = from.AddMonths(Months);
        var stateCodes = UsStates.All.Select(x => x.Code).ToArray();

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var rows = 0;

        async Task<int> Run(string sql, Action<NpgsqlParameterCollection>? parameters = null)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            parameters?.Invoke(command.Parameters);
            return await command.ExecuteNonQueryAsync(cancellationToken);
        }

        void Common(NpgsqlParameterCollection p)
        {
            p.AddWithValue("run", NpgsqlDbType.Uuid, (object?)triggeredByRunId ?? DBNull.Value);
            p.AddWithValue("now", NpgsqlDbType.TimestampTz, utcNow);
            p.AddWithValue("by", NpgsqlDbType.Varchar, NppesImporter.AuditUser);
        }

        await Run("DELETE FROM public.registration_month");
        await Run(
            """
            CREATE TEMP TABLE reg ON COMMIT DROP AS
            SELECT p.entity_type,
                   date_trunc('month', p.enumeration_date AT TIME ZONE 'UTC') AT TIME ZONE 'UTC' AS month,
                   t.taxonomy_code COLLATE "C" AS code,
                   CASE WHEN upper(btrim(p.practice_state)) COLLATE "C" = ANY(@states) THEN upper(btrim(p.practice_state)) COLLATE "C" END AS st
            FROM public.provider p
            LEFT JOIN LATERAL (
                SELECT y.taxonomy_code FROM public.provider_taxonomy y
                WHERE y.provider_id = p.id AND y.is_primary ORDER BY y.taxonomy_code COLLATE "C" LIMIT 1) t ON true
            WHERE p.entity_type IN (@individual, @organization)
              AND p.enumeration_date >= @from AND p.enumeration_date < @to
            """,
            p =>
            {
                p.AddWithValue("states", NpgsqlDbType.Array | NpgsqlDbType.Varchar, stateCodes);
                p.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
                p.AddWithValue("organization", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Organization);
                p.AddWithValue("from", NpgsqlDbType.TimestampTz, from);
                p.AddWithValue("to", NpgsqlDbType.TimestampTz, to);
            });

        const string Insert =
            """
            INSERT INTO public.registration_month
                (id, taxonomy_code, state, entity_type, month, count, computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), {code}, {state}, entity_type, month, count(*)::int, @run, @now, @by, @now, @by, @now
            FROM reg {where}
            GROUP BY {group}
            """;

        // all specialties, whole country
        rows += await Run(Insert.Replace("{code}", "''").Replace("{state}", "''").Replace("{where}", "").Replace("{group}", "entity_type, month"), Common);
        // one specialty, whole country
        rows += await Run(Insert.Replace("{code}", "code").Replace("{state}", "''").Replace("{where}", "WHERE code IS NOT NULL").Replace("{group}", "code, entity_type, month"), Common);
        // all specialties, one state
        rows += await Run(Insert.Replace("{code}", "''").Replace("{state}", "st").Replace("{where}", "WHERE st IS NOT NULL").Replace("{group}", "st, entity_type, month"), Common);
        // one specialty, one state
        rows += await Run(Insert.Replace("{code}", "code").Replace("{state}", "st").Replace("{where}", "WHERE code IS NOT NULL AND st IS NOT NULL").Replace("{group}", "code, st, entity_type, month"), Common);

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }
}
