-- Replaces provider_exclusion as one snapshot. Exact NPI only: rows without a matching provider never reach the table.
DELETE FROM public.provider_exclusion
--;
INSERT INTO public.provider_exclusion
    (id, provider_id, exclusion_type_code, exclusion_date, reinstatement_date, waiver_date, waiver_state, listed_general, listed_specialty,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.exclusion_type_code, d.exclusion_date, d.reinstatement_date, d.waiver_date, d.waiver_state,
       d.listed_general, d.listed_specialty, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.exclusion_type_code, s.exclusion_date)
           m.provider_id, s.exclusion_type_code, s.exclusion_date, s.reinstatement_date, s.waiver_date, s.waiver_state,
           s.listed_general, s.listed_specialty
    FROM stage.leie_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.exclusion_type_code, s.exclusion_date, s.reinstatement_date NULLS FIRST
) d
