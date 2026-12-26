-- Replaces the facility enrollments of the facility types the file contains (one file per run; the six types load independently).
-- An enrollment ID appearing twice keeps the row with the lowest NPI. An enrollment ID already stored under another type would break the
-- unique index and stop the run: the files never repeat an ID across types.
DELETE FROM public.facility_enrollment WHERE facility_type IN (SELECT DISTINCT facility_type FROM stage.facility_enrollment_row)
--;
INSERT INTO public.facility_enrollment
    (id, enrollment_id, facility_type, provider_type, ccn, npi, pac_id, organization_name, doing_business_as, organization_structure, enrollment_state,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.enrollment_id, d.facility_type, d.provider_type, d.ccn, d.npi, d.pac_id, d.organization_name, d.doing_business_as,
       d.organization_structure, d.enrollment_state, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.enrollment_id) s.*
    FROM stage.facility_enrollment_row s
    ORDER BY s.enrollment_id, s.npi
) d
