-- Replaces medicare_enrollment_location as one snapshot. Identical rows are kept once.
DELETE FROM public.medicare_enrollment_location
--;
INSERT INTO public.medicare_enrollment_location
    (id, enrollment_id, city, state, zip5, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.enrollment_id, d.city, d.state, d.zip5, @by, @now, @by, @now
FROM (SELECT DISTINCT enrollment_id, city, state, zip5 FROM stage.ppef_location_row) d
