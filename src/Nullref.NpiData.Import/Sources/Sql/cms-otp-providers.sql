-- Replaces provider_otp_enrollment as one snapshot (one row per provider; the earliest effective date of its rows).
DELETE FROM public.provider_otp_enrollment
--;
INSERT INTO public.provider_otp_enrollment
    (id, provider_id, effective_date, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), m.provider_id, min(s.effective_date), @by, @now, @by, @now
FROM stage.otp_row s
JOIN npi_map m ON m.npi = s.npi
GROUP BY m.provider_id
