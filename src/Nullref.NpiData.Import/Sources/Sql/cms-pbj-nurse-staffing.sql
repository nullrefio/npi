-- Replaces the quarters the file holds (one row per CCN and quarter, already summed by the importer) and then keeps the latest four quarters.
-- COLLATE "C" on the quarter comparisons: the column uses a non-deterministic collation.
DELETE FROM public.nursing_home_staffing WHERE quarter COLLATE "C" IN (SELECT DISTINCT quarter COLLATE "C" FROM stage.pbj_row)
--;
INSERT INTO public.nursing_home_staffing
    (id, ccn, quarter, days_reported, mean_census, rn_employee_hours, rn_contract_hours, lpn_employee_hours, lpn_contract_hours, aide_employee_hours,
     aide_contract_hours, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.ccn, d.quarter, d.days_reported, d.mean_census, d.rn_employee_hours, d.rn_contract_hours, d.lpn_employee_hours, d.lpn_contract_hours,
       d.aide_employee_hours, d.aide_contract_hours, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.ccn, s.quarter) s.*
    FROM stage.pbj_row s
    ORDER BY s.ccn, s.quarter
) d
--;
DELETE FROM public.nursing_home_staffing
WHERE quarter COLLATE "C" NOT IN (SELECT q.quarter FROM (SELECT DISTINCT quarter COLLATE "C" AS quarter FROM public.nursing_home_staffing ORDER BY 1 DESC LIMIT 4) q)
