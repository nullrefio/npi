-- Replaces provider_medicare_enrollment as one snapshot (one row per provider x enrollment ID).
DELETE FROM public.provider_medicare_enrollment
--;
INSERT INTO public.provider_medicare_enrollment
    (id, provider_id, enrollment_id, provider_type_code, provider_type_description, enrollment_state,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.enrollment_id, d.provider_type_code, d.provider_type_description, d.enrollment_state, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.enrollment_id)
           m.provider_id, s.enrollment_id, s.provider_type_code, s.provider_type_description, s.enrollment_state
    FROM stage.enrollment_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.enrollment_id, s.provider_type_code NULLS LAST, s.enrollment_state NULLS LAST
) d
