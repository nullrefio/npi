using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes <c>market_supply</c> (plan executive phase 1, G1): active individual providers per county and <b>primary</b> NUCC taxonomy code, located by practice ZIP
/// through <c>zip_county</c> (the same rule as <see cref="AreaSupply"/>), with the raw years-since-graduation bands, the two registration windows and the count who bill
/// Medicare through an organization. Bands and windows are counted from <paramref name="now"/> (the caller passes <c>IDateService</c>'s clock or a fixed time in tests).
/// The graduation year comes from CMS Doctors and Clinicians, so it covers Medicare billers only; a year before 1900 or after the current year is treated as unknown.
/// Runs after the NPPES, Doctors and Clinicians, ZIP-to-county and PPEF loads (after <see cref="BillingOrganizations"/>) and on demand (<c>recompute-market</c>); the whole
/// table is replaced in one transaction.
/// </summary>
internal static class MarketSupplyCompute
{
    internal const int FirstPlausibleGraduationYear = 1900;

    internal static async Task<int> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var delete = new NpgsqlCommand("DELETE FROM public.market_supply", connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
        {
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        // COLLATE "C" on the text columns of every join: they use a non-deterministic collation, which rules out hash joins.
        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO public.market_supply
                (id, county_fips, taxonomy_code, provider_count, known_graduation_year_count, years0to9, years10to19, years20to29, years30to39, years40plus,
                 new_npi_last90days, new_npi_last365days, billing_through_organization_count, computed_from_run_id, computed_timestamp,
                 created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), x.county_fips, x.code, count(*)::int,
                   (count(*) FILTER (WHERE x.age IS NOT NULL))::int,
                   (count(*) FILTER (WHERE x.age BETWEEN 0 AND 9))::int,
                   (count(*) FILTER (WHERE x.age BETWEEN 10 AND 19))::int,
                   (count(*) FILTER (WHERE x.age BETWEEN 20 AND 29))::int,
                   (count(*) FILTER (WHERE x.age BETWEEN 30 AND 39))::int,
                   (count(*) FILTER (WHERE x.age >= 40))::int,
                   (count(*) FILTER (WHERE x.enumeration_date >= @since90 AND x.enumeration_date <= @now))::int,
                   (count(*) FILTER (WHERE x.enumeration_date >= @since365 AND x.enumeration_date <= @now))::int,
                   (count(*) FILTER (WHERE x.bills))::int,
                   @run, @now, @by, @now, @by, @now
            FROM (
                SELECT z.county_fips, t.taxonomy_code AS code, p.enumeration_date,
                       CASE WHEN c.graduation_year BETWEEN @firstYear AND @year THEN @year - c.graduation_year END AS age,
                       EXISTS (SELECT 1 FROM public.provider_billing_organization b WHERE b.provider_id = p.id) AS bills
                FROM public.provider p
                JOIN public.zip_county z ON z.zip5 COLLATE "C" = p.practice_postal_code5 COLLATE "C"
                JOIN LATERAL (
                    SELECT y.taxonomy_code FROM public.provider_taxonomy y
                    WHERE y.provider_id = p.id AND y.is_primary ORDER BY y.taxonomy_code COLLATE "C" LIMIT 1) t ON true
                LEFT JOIN public.provider_clinician_profile c ON c.provider_id = p.id
                WHERE p.entity_type = @individual
                  AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)
            ) x
            GROUP BY x.county_fips, x.code
            """,
            connection,
            transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        insert.Parameters.AddWithValue("run", NpgsqlDbType.Uuid, (object?)triggeredByRunId ?? DBNull.Value);
        insert.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, utcNow);
        insert.Parameters.AddWithValue("since90", NpgsqlDbType.TimestampTz, utcNow.AddDays(-90));
        insert.Parameters.AddWithValue("since365", NpgsqlDbType.TimestampTz, utcNow.AddDays(-365));
        insert.Parameters.AddWithValue("year", NpgsqlDbType.Integer, utcNow.Year);
        insert.Parameters.AddWithValue("firstYear", NpgsqlDbType.Integer, FirstPlausibleGraduationYear);
        insert.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, NppesImporter.AuditUser);
        insert.Parameters.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
        var rows = await insert.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }
}
