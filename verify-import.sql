-- verify-import.sql: read-only checks on the local npi database. Run through verify-import.bat.
-- Optional psql variable: expected_nppes (data rows in the NPPES CSV, header excluded).
\pset pager off
\pset null '(null)'
\timing off
SET default_transaction_read_only = on;

\echo
\echo ===== 0. Connection =====
SELECT current_database() AS db, current_user AS usr, now() AS checked_at, version();

\echo
\echo ===== 1. Is an import still running? (a Running run means the load is NOT finished) =====
SELECT id, file_name, file_kind, status, rows_read, inserted, updated, unchanged, rejected,
       started_timestamp, finished_timestamp
FROM import_run WHERE status = 1 ORDER BY started_timestamp;

\echo
\echo ===== 2. Latest run per source (file_kind: 1 NppesFull 2 NppesWeekly 3 Taxonomy 4+ enrichment; status: 1 Running 2 Succeeded 3 Failed) =====
SELECT DISTINCT ON (file_kind) file_kind, status, file_name, rows_read, inserted, updated, unchanged,
       rejected, unmatched, started_timestamp, finished_timestamp, left(message, 80) AS message
FROM import_run ORDER BY file_kind, started_timestamp DESC;

\echo
\echo ===== 3. Failed runs =====
SELECT id, file_kind, file_name, started_timestamp, left(message, 150) AS message
FROM import_run WHERE status = 3 ORDER BY started_timestamp DESC LIMIT 20;

\echo
\echo ===== 4. Exact row count of every table (empty tables are marked) =====
SELECT table_name,
       (xpath('/row/c/text()', query_to_xml(format('SELECT count(*) AS c FROM %I.%I', table_schema, table_name), false, true, '')))[1]::text::bigint AS row_count
FROM information_schema.tables
WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__EFMigrationsHistory'
ORDER BY 2 DESC, 1;

\echo
\echo ===== 5. Empty tables (should be empty only for sources you have not loaded) =====
SELECT table_name
FROM information_schema.tables t
WHERE table_schema = 'public' AND table_type = 'BASE TABLE' AND table_name <> '__EFMigrationsHistory'
  AND NOT (xpath('/row/c/text()', query_to_xml(format('SELECT EXISTS (SELECT 1 FROM %I.%I) AS c', table_schema, table_name), false, true, '')))[1]::text::boolean
ORDER BY 1;

\echo
\echo ===== 6. NPPES spine: provider (expected = rows_read minus rejected of the latest NppesFull run) =====
SELECT count(*) AS providers,
       count(*) FILTER (WHERE entity_type = 1) AS individuals,
       count(*) FILTER (WHERE entity_type = 2) AS organizations,
       count(*) FILTER (WHERE npi COLLATE "C" !~ '^[0-9]{10}$') AS bad_npi_format,
       count(*) - count(DISTINCT npi) AS duplicate_npi,
       count(*) FILTER (WHERE entity_type = 1 AND last_name IS NULL) AS person_without_last_name,
       count(*) FILTER (WHERE entity_type = 2 AND organization_name IS NULL) AS org_without_name,
       count(*) FILTER (WHERE primary_taxonomy_code IS NULL) AS no_primary_taxonomy,
       count(*) FILTER (WHERE source_hash IS NULL OR source_hash = '') AS no_source_hash,
       count(*) FILTER (WHERE last_import_run_id IS NULL) AS no_import_run,
       count(*) FILTER (WHERE deactivation_date IS NOT NULL) AS deactivated,
       max(last_update_date) AS newest_last_update
FROM provider;

\echo
\echo ===== 7. NPPES vs the CSV (expected_nppes is set only when you pass "csv" to verify-import.bat) =====
\if :{?expected_nppes}
SELECT :expected_nppes::bigint AS csv_data_rows, count(*) AS provider_rows,
       :expected_nppes::bigint - count(*) AS missing,
       round(100.0 * count(*) / :expected_nppes::bigint, 3) AS pct_loaded
FROM provider;
\else
\echo (skipped: run verify-import.bat csv to count the CSV lines)
SELECT count(*) AS provider_rows FROM provider;
\endif

\echo
\echo ===== 8. Provider taxonomy: orphans and providers with none (about 11.95 M rows in full) =====
SELECT (SELECT count(*) FROM provider_taxonomy) AS taxonomy_rows,
       (SELECT count(*) FROM provider_taxonomy pt WHERE NOT EXISTS (SELECT 1 FROM provider p WHERE p.id = pt.provider_id)) AS orphan_rows,
       (SELECT count(*) FROM provider p WHERE NOT EXISTS (SELECT 1 FROM provider_taxonomy pt WHERE pt.provider_id = p.id)) AS providers_without_taxonomy,
       (SELECT count(*) FROM provider_taxonomy WHERE taxonomy_code NOT IN (SELECT code FROM taxonomy)) AS codes_not_in_nucc;

\echo
\echo ===== 9. Name cleanliness (importer strips special characters from person names; both should be 0) =====
-- COLLATE "C": the name columns use a case-insensitive (nondeterministic) collation, which Postgres cannot use with regexes.
SELECT count(*) FILTER (WHERE first_name COLLATE "C" ~ '[0-9!"#$%&()*+,./:;<=>?@\[\\\]^_`{|}~]' OR last_name COLLATE "C" ~ '[0-9!"#$%&()*+,./:;<=>?@\[\\\]^_`{|}~]' OR middle_name COLLATE "C" ~ '[0-9!"#$%&()*+,./:;<=>?@\[\\\]^_`{|}~]') AS names_with_bad_chars,
       count(*) FILTER (WHERE first_name COLLATE "C" ~ '(^|[[:space:]])-|-([[:space:]]|$)|/' OR last_name COLLATE "C" ~ '(^|[[:space:]])-|-([[:space:]]|$)|/') AS names_with_dangling_hyphen_or_slash
FROM provider WHERE entity_type = 1;

\echo
\echo ===== 10. Providers per state (top 10, sanity check on spread) =====
SELECT practice_state, count(*) FROM provider GROUP BY 1 ORDER BY 2 DESC LIMIT 10;

\echo
\echo ===== 11. Rows rejected by the importer (first 15) =====
SELECT r.file_kind, e.row_number, e.npi, left(e.message, 120) AS message
FROM import_run_error e JOIN import_run r ON r.id = e.import_run_id
ORDER BY r.started_timestamp DESC, e.row_number LIMIT 15;

\echo
\echo ===== 12. Enrichment tables with rows but no provider match (should be 0) =====
SELECT 'provider_clinician_profile' AS tbl, count(*) FROM provider_clinician_profile c WHERE NOT EXISTS (SELECT 1 FROM provider p WHERE p.id = c.provider_id)
UNION ALL SELECT 'provider_exclusion', count(*) FROM provider_exclusion c WHERE c.provider_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM provider p WHERE p.id = c.provider_id)
UNION ALL SELECT 'provider_medicare_enrollment', count(*) FROM provider_medicare_enrollment c WHERE NOT EXISTS (SELECT 1 FROM provider p WHERE p.id = c.provider_id);
