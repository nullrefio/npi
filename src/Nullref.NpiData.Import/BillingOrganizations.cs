using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes <c>provider_billing_organization</c> (plan executive phase 1, G1): the organizations an individual provider bills Medicare through, from the CMS PPEF
/// reassignments. A reassignment names two enrollment IDs; each is resolved to a provider through <c>provider_medicare_enrollment</c>. Only a pair whose giving side is
/// an individual and whose receiving side is an organization (NPPES entity type) counts; every other reassignment is dropped and counted by reason. One row per
/// individual provider and organization provider (a second enrollment of the same pair adds nothing). <b>Billing is not employment.</b> Runs after a full PPEF
/// reassignment or public enrollment load and on demand (<c>recompute-billing-orgs</c>); the whole table is replaced in one transaction.
/// </summary>
internal static class BillingOrganizations
{
    /// <summary>What a recompute did: the reassignments read, the rows kept, and how many were dropped for each reason (the reasons are exclusive, in this order).</summary>
    internal sealed record Result(int Reassignments, int Rows, int UnresolvedIndividual, int UnresolvedReceiving, int GivingIsOrganization, int ReceivingIsIndividual, int SamePair);

    internal static async Task<Result> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        async Task<NpgsqlCommand> Command(string sql, Action<NpgsqlParameterCollection>? parameters = null)
        {
            var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            parameters?.Invoke(command.Parameters);
            await Task.CompletedTask;
            return command;
        }

        await using (var delete = await Command("DELETE FROM public.provider_billing_organization"))
        {
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        // One provider per enrollment ID (the first by provider id, so a repeated ID cannot multiply rows). COLLATE "C" on both sides of every text join: the
        // columns use a non-deterministic collation, which rules out hash joins.
        await using (var enrollments = await Command(
            """
            CREATE TEMP TABLE enr ON COMMIT DROP AS
            SELECT DISTINCT ON (e.enrollment_id COLLATE "C") e.enrollment_id COLLATE "C" AS enrollment_id, e.provider_id, p.entity_type, e.enrollment_state
            FROM public.provider_medicare_enrollment e
            JOIN public.provider p ON p.id = e.provider_id
            ORDER BY e.enrollment_id COLLATE "C", e.provider_id
            """))
        {
            await enrollments.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var pairs = await Command(
            """
            CREATE TEMP TABLE pair ON COMMIT DROP AS
            SELECT r.individual_enrollment_id, r.receiving_enrollment_id,
                   g.provider_id AS giving_provider, g.entity_type AS giving_type,
                   o.provider_id AS receiving_provider, o.entity_type AS receiving_type, o.enrollment_state AS receiving_state
            FROM public.medicare_reassignment r
            LEFT JOIN enr g ON g.enrollment_id = r.individual_enrollment_id COLLATE "C"
            LEFT JOIN enr o ON o.enrollment_id = r.receiving_enrollment_id COLLATE "C"
            """))
        {
            await pairs.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var insert = await Command(
            """
            INSERT INTO public.provider_billing_organization
                (id, provider_id, organization_provider_id, individual_enrollment_id, organization_enrollment_id, enrollment_state,
                 computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), x.giving_provider, x.receiving_provider, x.individual_enrollment_id, x.receiving_enrollment_id, x.receiving_state,
                   @run, @now, @by, @now, @by, @now
            FROM (
                SELECT DISTINCT ON (giving_provider, receiving_provider) *
                FROM pair
                WHERE giving_type = @individual AND receiving_type = @organization
                ORDER BY giving_provider, receiving_provider, individual_enrollment_id COLLATE "C", receiving_enrollment_id COLLATE "C"
            ) x
            """,
            p =>
            {
                p.AddWithValue("run", NpgsqlDbType.Uuid, (object?)triggeredByRunId ?? DBNull.Value);
                p.AddWithValue("now", NpgsqlDbType.TimestampTz, utcNow);
                p.AddWithValue("by", NpgsqlDbType.Varchar, NppesImporter.AuditUser);
                p.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
                p.AddWithValue("organization", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Organization);
            });
        var rows = await insert.ExecuteNonQueryAsync(cancellationToken);

        await using var count = await Command(
            """
            SELECT count(*)::int,
                   (count(*) FILTER (WHERE giving_provider IS NULL))::int,
                   (count(*) FILTER (WHERE giving_provider IS NOT NULL AND receiving_provider IS NULL))::int,
                   (count(*) FILTER (WHERE giving_provider IS NOT NULL AND receiving_provider IS NOT NULL AND giving_type = @organization))::int,
                   (count(*) FILTER (WHERE giving_type = @individual AND receiving_provider IS NOT NULL AND receiving_type = @individual))::int
            FROM pair
            """,
            p => p.AddWithValue("organization", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Organization));
        count.Parameters.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
        int reassignments, unresolvedIndividual, unresolvedReceiving, givingIsOrganization, receivingIsIndividual;
        await using (var reader = await count.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            reassignments = reader.GetInt32(0);
            unresolvedIndividual = reader.GetInt32(1);
            unresolvedReceiving = reader.GetInt32(2);
            givingIsOrganization = reader.GetInt32(3);
            receivingIsIndividual = reader.GetInt32(4);
        }

        await transaction.CommitAsync(cancellationToken);

        // The rest of the pairs resolved to an individual and an organization but repeat an earlier pair (a second enrollment of the same two providers).
        var samePair = reassignments - rows - unresolvedIndividual - unresolvedReceiving - givingIsOrganization - receivingIsIndividual;
        return new Result(reassignments, rows, unresolvedIndividual, unresolvedReceiving, givingIsOrganization, receivingIsIndividual, Math.Max(0, samePair));
    }
}
