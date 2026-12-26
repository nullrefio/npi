-- Replaces medicare_additional_npi as one snapshot. Duplicate pairs are kept once.
DELETE FROM public.medicare_additional_npi
--;
INSERT INTO public.medicare_additional_npi
    (id, enrollment_id, npi, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.enrollment_id, d.npi, @by, @now, @by, @now
FROM (SELECT DISTINCT enrollment_id, npi FROM stage.ppef_additional_npi_row) d
