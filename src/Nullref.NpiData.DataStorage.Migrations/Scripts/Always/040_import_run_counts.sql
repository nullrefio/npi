-- Fills in the provider counts (total, individuals, organizations) on the latest successful NPPES import run when
-- it finished before the counts were stored. The importer writes them itself from now on, so after the first run of
-- this script it does nothing: it does not touch the 9.5M-row table unless that one run is missing its counts.
DO $$
DECLARE
    run_id uuid;
BEGIN
    -- status 2 = Succeeded; file_kind 1 = NppesFull, 2 = NppesWeekly (ImportRunStatusConstants / ImportFileKindConstants)
    SELECT id INTO run_id
    FROM public.import_run
    WHERE status = 2 AND file_kind IN (1, 2)
    ORDER BY finished_timestamp DESC, id DESC
    LIMIT 1;

    IF run_id IS NOT NULL
       AND EXISTS (SELECT 1 FROM public.import_run WHERE id = run_id AND total_providers = 0) THEN
        UPDATE public.import_run r
        SET total_providers = c.total,
            individual_count = c.individuals,
            organization_count = c.organizations
        FROM (
            SELECT count(*) AS total,
                   count(*) FILTER (WHERE entity_type = 1) AS individuals,
                   count(*) FILTER (WHERE entity_type = 2) AS organizations
            FROM public.provider
        ) c
        WHERE r.id = run_id AND c.total > 0;
    END IF;
END $$;
