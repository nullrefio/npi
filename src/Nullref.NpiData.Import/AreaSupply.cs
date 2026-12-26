using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes <c>area_provider_supply</c> (plan W7.2): active individual providers per county and taxonomy group, from our own NPPES data, and the
/// same count per 100,000 residents when the county's ACS population is loaded. The county of a provider is the county of the practice ZIP
/// (<c>zip_county</c>), which is approximate. The group is the group of the provider's <b>primary</b> taxonomy (<see cref="TaxonomyGroups"/>); a provider whose
/// primary taxonomy is in no group is not counted. Runs after every finished NPPES import, after a Census ACS or ZIP-to-county load (they change the
/// population and the county), and on demand (<c>recompute-supply</c>). The whole table is replaced in one transaction, so a reader never sees a half-filled one.
/// </summary>
internal static class AreaSupply
{
    internal static async Task<int> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        // The group of every taxonomy code, from the checked-in map (one source of truth for the import and the API).
        var codes = new List<string>();
        var groups = new List<string>();
        await using (var read = new NpgsqlCommand("SELECT code, classification, specialization FROM public.taxonomy", connection))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var group = TaxonomyGroups.Find(reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2));
                if (group is not null)
                {
                    codes.Add(reader.GetString(0));
                    groups.Add(group);
                }
            }
        }

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var create = new NpgsqlCommand(
            "CREATE TEMP TABLE tax_group (code varchar(10) COLLATE \"C\" NOT NULL, grp varchar(50) NOT NULL) ON COMMIT DROP", connection, transaction))
        {
            await create.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var fill = new NpgsqlCommand("INSERT INTO tax_group SELECT * FROM unnest(@codes, @groups)", connection, transaction))
        {
            fill.Parameters.AddWithValue("codes", NpgsqlDbType.Array | NpgsqlDbType.Varchar, codes.ToArray());
            fill.Parameters.AddWithValue("groups", NpgsqlDbType.Array | NpgsqlDbType.Varchar, groups.ToArray());
            await fill.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var delete = new NpgsqlCommand("DELETE FROM public.area_provider_supply", connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
        {
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        // COLLATE "C" on both sides of every join between text columns: the columns use a non-deterministic collation, which rules out hash joins.
        await using var insert = new NpgsqlCommand(
            """
            INSERT INTO public.area_provider_supply
                (id, county_fips, taxonomy_group, provider_count, per100k, computed_from_run_id, computed_timestamp,
                 created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), c.county_fips, c.grp, c.n,
                   CASE WHEN d.population > 0 THEN round(c.n * 100000.0 / d.population, 2) END,
                   @run, @now, @by, @now, @by, @now
            FROM (
                SELECT z.county_fips, g.grp, count(DISTINCT p.id)::int AS n
                FROM public.provider p
                JOIN public.zip_county z ON z.zip5 COLLATE "C" = p.practice_postal_code5 COLLATE "C"
                JOIN public.provider_taxonomy t ON t.provider_id = p.id AND t.is_primary
                JOIN tax_group g ON g.code = t.taxonomy_code COLLATE "C"
                WHERE p.entity_type = @individual
                  AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)
                GROUP BY z.county_fips, g.grp
            ) c
            LEFT JOIN public.area_demographics d
                   ON d.geography_type = @county AND d.geography_code COLLATE "C" = c.county_fips COLLATE "C"
            """,
            connection,
            transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        insert.Parameters.AddWithValue("run", NpgsqlDbType.Uuid, (object?)triggeredByRunId ?? DBNull.Value);
        insert.Parameters.AddWithValue("now", NpgsqlDbType.TimestampTz, DateTime.SpecifyKind(now, DateTimeKind.Utc));
        insert.Parameters.AddWithValue("by", NpgsqlDbType.Varchar, "import");
        insert.Parameters.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
        insert.Parameters.AddWithValue("county", NpgsqlDbType.Integer, (int)AreaGeographyConstants.County);
        var rows = await insert.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return rows;
    }
}
