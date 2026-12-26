-- Replaces provider_revalidation_due as one snapshot (one row per provider and enrollment id; the earliest date wins).
DELETE FROM public.provider_revalidation_due
--;
INSERT INTO public.provider_revalidation_due
    (id, provider_id, enrollment_id, due_date, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.enrollment_id, d.due_date, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.enrollment_id) m.provider_id, s.enrollment_id, s.due_date
    FROM stage.revalidation_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.enrollment_id, s.due_date
) d
