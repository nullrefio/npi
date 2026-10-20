-- Search performance (specialty and ZIP searches timed out on the full database).
-- "Any slot" specialty search is EXISTS (provider_taxonomy WHERE taxonomy_code = ANY(codes) AND provider_id = provider.id).
-- With (taxonomy_code, provider_id) the semi join is answered from the index alone, without visiting the 12M-row heap.
-- Idempotent; the first run on a loaded database builds the index once. The single-column ix_provider_taxonomy_taxonomy_code
-- (from the model) is kept: it is a prefix of this one, but dropping a model index would put the model snapshot out of step.
CREATE INDEX IF NOT EXISTS ix_provider_taxonomy_taxonomy_code_provider_id
    ON provider_taxonomy (taxonomy_code, provider_id);

-- Planner statistics for the secondary-location and taxonomy tables (the importer analyzes provider and provider_taxonomy only).
ANALYZE provider_practice_location;
ANALYZE provider_taxonomy;

-- Name prefix searches ORDER BY last_name, npi with a LIMIT. With default statistics the planner over-estimated the matches
-- for a rare name (36k estimated, 2.6k actual) and walked the (last_name, first_name) index filtering rows, which took ~11 s.
-- More detailed statistics on the searched name columns fix the estimate so it uses the prefix indexes. The setting is persistent;
-- the importer's ANALYZE of provider (BatchMerger.AnalyzeTables) then gathers the larger sample.
ALTER TABLE provider ALTER COLUMN last_name SET STATISTICS 1000;
ALTER TABLE provider ALTER COLUMN first_name SET STATISTICS 1000;
ALTER TABLE provider ALTER COLUMN organization_name SET STATISTICS 1000;
