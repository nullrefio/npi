-- Replaces provider_revocation as one snapshot (one row per provider x revocation date x reason code).
DELETE FROM public.provider_revocation
--;
INSERT INTO public.provider_revocation
    (id, provider_id, revocation_date, reason_code, reason_description, reenrollment_bar_end_date, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.revocation_date, d.reason_code, d.reason_description, d.bar_end_date, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.revocation_date, s.reason_code)
           m.provider_id, s.revocation_date, s.reason_code, s.reason_description, s.bar_end_date
    FROM stage.revocation_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.revocation_date NULLS FIRST, s.reason_code NULLS FIRST, s.bar_end_date DESC NULLS LAST
) d
