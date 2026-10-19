-- Replaces medicare_reassignment as one snapshot. Duplicate pairs are kept once.
DELETE FROM public.medicare_reassignment
--;
INSERT INTO public.medicare_reassignment
    (id, individual_enrollment_id, receiving_enrollment_id, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.individual_enrollment_id, d.receiving_enrollment_id, @by, @now, @by, @now
FROM (SELECT DISTINCT individual_enrollment_id, receiving_enrollment_id FROM stage.ppef_reassignment_row) d
