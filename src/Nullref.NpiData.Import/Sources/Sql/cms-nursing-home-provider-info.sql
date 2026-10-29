-- Replaces nursing_home_profile as one snapshot, one row per CCN (a repeated CCN keeps the row with the latest processing date).
DELETE FROM public.nursing_home_profile
--;
INSERT INTO public.nursing_home_profile
    (id, ccn, ownership_type, certified_beds, chain_id, chain_name, chain_facility_count, overall_rating, staffing_rating, total_nurse_hours_per_resident_day,
     total_nursing_turnover, rn_turnover, administrators_left, changed_ownership_last12months, processing_date, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.ccn, d.ownership_type, d.certified_beds, d.chain_id, d.chain_name, d.chain_facility_count, d.overall_rating, d.staffing_rating,
       d.total_nurse_hours, d.total_turnover, d.rn_turnover, d.administrators_left, d.changed_ownership, d.processing_date, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.ccn) s.*
    FROM stage.nursing_home_row s
    ORDER BY s.ccn, s.processing_date DESC NULLS LAST
) d
