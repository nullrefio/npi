-- Replaces provider_part_d_summary as one snapshot (one row per provider; the data year is the run's --DataYear).
DELETE FROM public.provider_part_d_summary
--;
INSERT INTO public.provider_part_d_summary
    (id, provider_id, data_year, claims, beneficiaries, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.claims, d.beneficiaries, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id) m.provider_id, s.claims, s.beneficiaries
    FROM stage.part_d_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.claims DESC NULLS LAST, s.beneficiaries DESC NULLS LAST
) d
