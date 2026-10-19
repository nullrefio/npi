-- Replaces medicare_enrollment_specialty as one snapshot. One row per enrollment and provider type code.
DELETE FROM public.medicare_enrollment_specialty
--;
INSERT INTO public.medicare_enrollment_specialty
    (id, enrollment_id, provider_type_code, provider_type_description, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.enrollment_id, d.provider_type_code, d.provider_type_description, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (enrollment_id, provider_type_code) enrollment_id, provider_type_code, provider_type_description
    FROM stage.ppef_specialty_row
    ORDER BY enrollment_id, provider_type_code, provider_type_description NULLS LAST
) d
