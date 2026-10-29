# Profile: ownership explorer (executive phase 1, G5)

The ownership explorer counts what CMS publishes in the facility enrollment and All Owners files (see `profile-cms-facility-enrollment.md`). It is **neutral**: it says nothing about the quality of care, it takes no side on any ownership type, and a flag CMS leaves empty is **not published**, never "no". Only organization owners have a list or a page; a person who owns a facility is shown on that facility's page only.

## Status: not measured on the full database

This was built and tested on the fixture (two enrolled facilities, four owners) and on a scratch PostgreSQL database. The full facility files (about 58,000 enrollments and 830,000 owner rows across six types) were not loaded. Run the queries below on the full database and replace this section with the numbers. The API answers are cached for one hour.

## Definitions

- **An enrollment's answer for a flag** is computed over the *organization* owners listed on it:
  - **yes** when any organization owner row has the flag `true`,
  - **no** when at least one organization owner row has an answer (`true` or `false`) and none is `true`,
  - **not published** when no organization owner row has an answer, including enrollments whose owners are all people and enrollments with no owner row.
- **Flags**: `is_private_equity`, `is_holding_company`, `is_reit`, `is_for_profit`, `is_non_profit` on `facility_owner` (CMS's `Y`/`N`; empty is null).
- **Role**: CMS lists officers, directors and managers as well as owners. A row is a *financial interest* when the role code is 34, 35, 36, 37, 38, 39, 85 or 86 (`OwnershipRoles.InterestCodes`); the owner page labels any other role as "not an ownership interest".
- **Owner list**: group `facility_owner` rows with `owner_type = 'Organization'` by `owner_pac_id`; the count is distinct `enrollment_id`.

## Queries

Facility counts and yes/no/not published for one flag and one facility type (what `GET api/v1/ownership/summary` computes, here for private equity). Run `EXPLAIN (ANALYZE, BUFFERS)` and record the time.

```sql
WITH per_enrollment AS (
  SELECT e.enrollment_id, e.facility_type,
         bool_or(o.is_private_equity IS TRUE)      AS yes,
         bool_or(o.is_private_equity IS NOT NULL)  AS known
  FROM facility_enrollment e
  LEFT JOIN facility_owner o
    ON o.enrollment_id COLLATE "C" = e.enrollment_id COLLATE "C" AND o.owner_type = 2  -- Organization
  GROUP BY e.enrollment_id, e.facility_type)
SELECT facility_type,
       count(*) FILTER (WHERE yes)                 AS yes,
       count(*) FILTER (WHERE known AND NOT yes)   AS no,
       count(*) FILTER (WHERE NOT known)           AS not_published
FROM per_enrollment GROUP BY facility_type ORDER BY facility_type;
```

The owner list (`GET api/v1/ownership/owners`), most facilities first:

```sql
SELECT owner_pac_id, max(owner_name) AS name, count(DISTINCT enrollment_id) AS facilities
FROM facility_owner WHERE owner_type = 2
GROUP BY owner_pac_id ORDER BY facilities DESC, owner_pac_id LIMIT 25;
```

Owners with no flag answered at all (`flag=NonePublished`):

```sql
SELECT count(*) FROM (
  SELECT owner_pac_id FROM facility_owner WHERE owner_type = 2 GROUP BY owner_pac_id
  HAVING NOT bool_or(is_private_equity IS NOT NULL OR is_holding_company IS NOT NULL OR is_reit IS NOT NULL
                     OR is_for_profit IS NOT NULL OR is_non_profit IS NOT NULL)) x;
```

## Figures to record

| Figure | Query | Measured |
|---|---|---|
| Enrolled facilities by type | `SELECT facility_type, count(*) FROM facility_enrollment GROUP BY 1` | not measured |
| Distinct organization owners (PAC IDs) | `SELECT count(DISTINCT owner_pac_id) FROM facility_owner WHERE owner_type = 2` | not measured |
| Largest organization owner (facilities) | the owner list query | not measured |
| Share of enrollments with every flag "not published" | the summary query, `not_published / count(*)` | not measured |
| Enrollments with a CCN that is not six characters (no facility page) | `SELECT count(*) FROM facility_enrollment WHERE length(ccn) <> 6` | not measured |
| Summary query time (cold) | `EXPLAIN (ANALYZE, BUFFERS)` | not measured |
| Owner list query time (cold, no filter) | `EXPLAIN (ANALYZE, BUFFERS)` | not measured |
| Largest owner page (rows in `facilities`, limit 2,000) | owner detail for the largest PAC ID | not measured |

## Commands to run

```
$env:NPI_TEST_CONNECTION = "Host=localhost;Database=<scratch>;Username=postgres;Password=..."
dotnet test src/Nullref.NpiData.DataStorage.Services.Core.Tests --filter "FullyQualifiedName~PostgresOwnershipTests"
```

The Postgres test runs the summary, owner list, owner detail and map-point queries on a scratch database with the non-deterministic collation of the text columns and must give the in-memory answers. It truncates the provider tables, so use a scratch database.

## Known limits

- The summary and the owner list read `facility_owner` directly and group in the database; they are not precomputed. If the cold times on the full database are slow, add a computed table in the importer (like `market_supply`) rather than caching longer.
- `facility_owner.facility_type` is a copy of the enrollment's type; the summary groups by the enrollment's own type.
- The facility map places only enrollments whose CCN is in the facility lookup (`facility.postal_code` joined to `zip_geo`); enrollments of other types have no location in the data. The owner page says so.
- Enrollments whose CCN is not six characters have no facility page; their rows on the owner page are not links.
