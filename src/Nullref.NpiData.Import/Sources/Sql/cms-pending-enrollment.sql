-- Replaces the provider_medicare_pending rows of the category in the staged file (each file is one category; the other is left alone).
DELETE FROM public.provider_medicare_pending WHERE category IN (SELECT DISTINCT category FROM stage.pending_row)
--;
INSERT INTO public.provider_medicare_pending
    (id, provider_id, category, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.category, @by, @now, @by, @now
FROM (
    SELECT DISTINCT m.provider_id, s.category
    FROM stage.pending_row s
    JOIN npi_map m ON m.npi = s.npi
) d
