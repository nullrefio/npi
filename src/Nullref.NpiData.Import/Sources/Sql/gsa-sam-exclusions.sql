-- Replaces provider_sam_exclusion as one snapshot. Exact NPI only: rows without a matching provider never reach the table.
-- One row per provider and SAM number. The extract repeats some listings under several SAM numbers; they are stored as published.
DELETE FROM public.provider_sam_exclusion
--;
INSERT INTO public.provider_sam_exclusion
    (id, provider_id, sam_number, classification, exclusion_program, exclusion_type, excluding_agency, active_date, termination_date, is_indefinite, created_in_sam_date,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.sam_number, d.classification, d.exclusion_program, d.exclusion_type, d.excluding_agency, d.active_date, d.termination_date,
       d.is_indefinite, d.created_in_sam_date, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.sam_number)
           m.provider_id, s.sam_number, s.classification, s.exclusion_program, s.exclusion_type, s.excluding_agency, s.active_date, s.termination_date,
           s.is_indefinite, s.created_in_sam_date
    FROM stage.sam_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.sam_number, s.active_date NULLS FIRST
) d
