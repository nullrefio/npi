-- Replaces provider_opt_out as one snapshot (one row per provider x effective date).
DELETE FROM public.provider_opt_out
--;
INSERT INTO public.provider_opt_out
    (id, provider_id, opt_out_effective_date, opt_out_end_date, specialty, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.effective_date, d.end_date, d.specialty, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.effective_date)
           m.provider_id, s.effective_date, s.end_date, s.specialty
    FROM stage.opt_out_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.effective_date, s.end_date DESC NULLS FIRST
) d
