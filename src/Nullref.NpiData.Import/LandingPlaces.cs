using Npgsql;
using NpgsqlTypes;

namespace Nullref.NpiData.Import;

/// <summary>
/// Recomputes the two tables behind the search-engine landing pages (plan W9): <c>landing_city</c> (a city as NPPES practice addresses name it, with its
/// active individual providers) and <c>landing_specialty_area</c> (active individuals per primary taxonomy in a state, and in a city from the indexing
/// threshold). Runs after every finished NPPES import, after a ZIP-to-county load (the county of a city changes), and on demand (<c>recompute-landing</c>).
/// Both tables are replaced in one transaction, so a reader never sees a half-filled page set.
/// <para>
/// A city is a (state, city text) pair. When two counties each hold a real share of one name (<see cref="SplitMinShare"/> and <see cref="SplitMinProviders"/>)
/// the name is two different places and gets one page per county, with the county in the slug; otherwise one page covers the name and the county is only
/// the one most providers practice in. Two names that make the same slug get a number.
/// </para>
/// </summary>
internal static class LandingPlaces
{
    /// <summary>A city and a specialty page is indexable from this many providers, and a city is kept from the same number (plan W-D10).</summary>
    internal const int IndexingThreshold = LandingRules.IndexingThreshold;

    internal const double SplitMinShare = LandingRules.SplitMinShare;
    internal const int SplitMinProviders = LandingRules.SplitMinProviders;

    internal sealed record CityCounty(string State, string City, string? CountyFips, int Count);

    internal sealed record CityPage(string State, string Slug, string City, string? CountyFips, bool Split, int Count);

    /// <summary>The pages for the counted (state, city, county) triples. Pure, so the split and slug rules are tested without a database.</summary>
    internal static List<CityPage> BuildPages(IEnumerable<CityCounty> counted, IReadOnlyDictionary<string, string> countyNames)
    {
        var pages = new List<CityPage>();
        foreach (var byName in counted.Where(x => Slugs.Make(x.City).Length > 0).GroupBy(x => (x.State, x.City)))
        {
            var rows = byName.ToList();
            var total = rows.Sum(x => x.Count);
            var strong = rows.Where(x => x.CountyFips is not null && x.Count >= SplitMinProviders && x.Count >= SplitMinShare * total).ToList();
            if (strong.Count >= 2)
            {
                foreach (var row in rows.Where(x => x.CountyFips is not null))
                {
                    pages.Add(new CityPage(row.State, Slugs.Make(row.City), row.City, row.CountyFips, true, row.Count));
                }

                // providers whose ZIP has no county cannot be placed on a split page
                continue;
            }

            var main = rows.Where(x => x.CountyFips is not null).OrderByDescending(x => x.Count).ThenBy(x => x.CountyFips, StringComparer.Ordinal).FirstOrDefault();
            pages.Add(new CityPage(byName.Key.State, Slugs.Make(byName.Key.City), byName.Key.City, main?.CountyFips, false, total));
        }

        // Unique slugs within a state: the biggest page keeps the plain slug; a split page adds its county, anything left gets a number.
        var result = new List<CityPage>();
        foreach (var state in pages.GroupBy(x => x.State))
        {
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var page in state.OrderByDescending(x => x.Count).ThenBy(x => x.City, StringComparer.Ordinal).ThenBy(x => x.CountyFips, StringComparer.Ordinal))
            {
                var slug = page.Slug;
                if (page.Split && page.CountyFips is not null)
                {
                    var county = countyNames.TryGetValue(page.CountyFips, out var name) ? Slugs.Make(name) : page.CountyFips;
                    slug = Slugs.Make($"{page.City} {county}");
                }

                var candidate = slug;
                for (var n = 2; !taken.Add(candidate); n++)
                {
                    candidate = $"{slug[..Math.Min(slug.Length, Slugs.MaxLength - 4)]}-{n}";
                }

                result.Add(page with { Slug = candidate });
            }
        }

        return result;
    }

    internal static async Task<(int Cities, int Rows)> Recompute(NpgsqlConnection connection, Guid? triggeredByRunId, DateTime now, CancellationToken cancellationToken)
    {
        var stateCodes = UsStates.All.Select(x => x.Code).ToArray();
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        async Task Run(string sql, Action<NpgsqlParameterCollection>? parameters = null)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
            parameters?.Invoke(command.Parameters);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await Run("DELETE FROM public.landing_specialty_area");
        await Run("DELETE FROM public.landing_city");

        // One county per ZIP (the one with the biggest share), and one name per county. COLLATE "C" on the text columns: they use a non-deterministic collation.
        await Run(
            """
            CREATE TEMP TABLE zip_one ON COMMIT DROP AS
            SELECT DISTINCT ON (zip5 COLLATE "C") zip5 COLLATE "C" AS zip5, county_fips COLLATE "C" AS county_fips
            FROM public.zip_county
            ORDER BY zip5 COLLATE "C", area_share DESC NULLS LAST, county_fips COLLATE "C"
            """);
        await Run(
            """
            CREATE TEMP TABLE prov ON COMMIT DROP AS
            SELECT upper(btrim(p.practice_state)) COLLATE "C" AS st,
                   upper(btrim(p.practice_city)) COLLATE "C" AS city,
                   z.county_fips,
                   t.taxonomy_code COLLATE "C" AS code
            FROM public.provider p
            LEFT JOIN zip_one z ON z.zip5 = p.practice_postal_code5 COLLATE "C"
            LEFT JOIN LATERAL (
                SELECT x.taxonomy_code FROM public.provider_taxonomy x
                WHERE x.provider_id = p.id AND x.is_primary ORDER BY x.taxonomy_code LIMIT 1) t ON true
            WHERE p.entity_type = @individual
              AND (p.deactivation_date IS NULL OR p.reactivation_date > p.deactivation_date)
              AND upper(btrim(p.practice_state)) COLLATE "C" = ANY(@states)
            """,
            p =>
            {
                p.AddWithValue("individual", NpgsqlDbType.Integer, (int)NpiEntityTypeConstants.Individual);
                p.AddWithValue("states", NpgsqlDbType.Array | NpgsqlDbType.Varchar, stateCodes);
            });

        // State rows: every count. The row with an empty taxonomy code is the state total (all specialties, and providers with no primary taxonomy).
        await Run(
            """
            INSERT INTO public.landing_specialty_area
                (id, taxonomy_code, state, city_slug, provider_count, computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), '', st, '', count(*)::int, @run, @now, @by, @now, @by, @now
            FROM prov
            GROUP BY st
            """,
            p => AddCommon(p, triggeredByRunId, utcNow));

        // State rows per taxonomy.
        await Run(
            """
            INSERT INTO public.landing_specialty_area
                (id, taxonomy_code, state, city_slug, provider_count, computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
            SELECT gen_random_uuid(), code, st, '', count(*)::int, @run, @now, @by, @now, @by, @now
            FROM prov WHERE code IS NOT NULL
            GROUP BY code, st
            """,
            p => AddCommon(p, triggeredByRunId, utcNow));

        // Cities.
        var counted = new List<CityCounty>();
        await using (var read = new NpgsqlCommand(
            "SELECT st, city, county_fips, count(*)::int FROM prov WHERE city IS NOT NULL AND city <> '' GROUP BY st, city, county_fips", connection, transaction) { CommandTimeout = ImportDb.CommandTimeoutSeconds })
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                counted.Add(new CityCounty(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetInt32(3)));
            }
        }

        var countyNames = new Dictionary<string, string>(StringComparer.Ordinal);
        await using (var read = new NpgsqlCommand(
            "SELECT DISTINCT ON (county_fips COLLATE \"C\") county_fips COLLATE \"C\", county_name FROM public.zip_county WHERE county_name IS NOT NULL ORDER BY county_fips COLLATE \"C\", zip5 COLLATE \"C\"", connection, transaction))
        await using (var reader = await read.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                countyNames[reader.GetString(0)] = reader.GetString(1);
            }
        }

        var pages = BuildPages(counted, countyNames).Where(x => x.Count >= IndexingThreshold).ToList();
        if (pages.Count > 0)
        {
            await Run(
                """
                INSERT INTO public.landing_city
                    (id, state, city_slug, city_name, county_fips, county_name, split_by_county, provider_count, computed_from_run_id, computed_timestamp,
                     created_by, created_timestamp, modified_by, modified_timestamp)
                SELECT gen_random_uuid(), s, slug, c, f, n, sp, k, @run, @now, @by, @now, @by, @now
                FROM unnest(@states, @slugs, @cities, @fips, @cnames, @splits, @counts) AS u(s, slug, c, f, n, sp, k)
                """,
                p =>
                {
                    AddCommon(p, triggeredByRunId, utcNow);
                    p.AddWithValue("states", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.State).ToArray());
                    p.AddWithValue("slugs", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.Slug).ToArray());
                    p.AddWithValue("cities", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.City).ToArray());
                    p.AddWithValue("fips", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => (object?)x.CountyFips ?? DBNull.Value).ToArray());
                    p.AddWithValue("cnames", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.CountyFips is not null && countyNames.TryGetValue(x.CountyFips, out var name) ? (object)name : DBNull.Value).ToArray());
                    p.AddWithValue("splits", NpgsqlDbType.Array | NpgsqlDbType.Boolean, pages.Select(x => x.Split).ToArray());
                    p.AddWithValue("counts", NpgsqlDbType.Array | NpgsqlDbType.Integer, pages.Select(x => x.Count).ToArray());
                });

            // The page of every provider: a split page by (state, city, county), the others by (state, city).
            await Run(
                """
                CREATE TEMP TABLE city_page ON COMMIT DROP AS
                SELECT s COLLATE "C" AS st, c COLLATE "C" AS city, f COLLATE "C" AS county_fips, sp AS split, slug COLLATE "C" AS slug
                FROM unnest(@states, @cities, @fips, @splits, @slugs) AS u(s, c, f, sp, slug)
                """,
                p =>
                {
                    p.AddWithValue("states", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.State).ToArray());
                    p.AddWithValue("cities", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.City).ToArray());
                    p.AddWithValue("fips", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => (object?)x.CountyFips ?? DBNull.Value).ToArray());
                    p.AddWithValue("splits", NpgsqlDbType.Array | NpgsqlDbType.Boolean, pages.Select(x => x.Split).ToArray());
                    p.AddWithValue("slugs", NpgsqlDbType.Array | NpgsqlDbType.Varchar, pages.Select(x => x.Slug).ToArray());
                });
            await Run(
                """
                INSERT INTO public.landing_specialty_area
                    (id, taxonomy_code, state, city_slug, provider_count, computed_from_run_id, computed_timestamp, created_by, created_timestamp, modified_by, modified_timestamp)
                SELECT gen_random_uuid(), x.code, x.st, x.slug, x.n, @run, @now, @by, @now, @by, @now
                FROM (
                    SELECT v.code, v.st, g.slug, count(*)::int AS n
                    FROM prov v
                    JOIN city_page g ON g.st = v.st AND g.city = v.city AND ((g.split AND g.county_fips = v.county_fips) OR NOT g.split)
                    WHERE v.code IS NOT NULL
                    GROUP BY v.code, v.st, g.slug
                ) x
                WHERE x.n >= @threshold
                """,
                p =>
                {
                    AddCommon(p, triggeredByRunId, utcNow);
                    p.AddWithValue("threshold", NpgsqlDbType.Integer, IndexingThreshold);
                });
        }

        var rows = 0;
        await using (var count = new NpgsqlCommand("SELECT count(*) FROM public.landing_specialty_area", connection, transaction))
        {
            rows = Convert.ToInt32(await count.ExecuteScalarAsync(cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        return (pages.Count, rows);
    }

    private static void AddCommon(NpgsqlParameterCollection p, Guid? runId, DateTime now)
    {
        p.AddWithValue("run", NpgsqlDbType.Uuid, (object?)runId ?? DBNull.Value);
        p.AddWithValue("now", NpgsqlDbType.TimestampTz, now);
        p.AddWithValue("by", NpgsqlDbType.Varchar, "import");
    }
}
