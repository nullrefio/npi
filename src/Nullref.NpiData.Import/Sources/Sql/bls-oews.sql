-- Replaces occupation_wage as one snapshot (the year is the run's --DataYear). One row per area and occupation.
DELETE FROM public.occupation_wage
--;
INSERT INTO public.occupation_wage
    (id, year, area_code, area_name, soc_code, occupation_title, employment, hourly_median, annual_p10, annual_p25, annual_median, annual_p75, annual_p90,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.area_code, d.area_name, d.soc_code, d.occupation_title,
       d.employment, d.hourly_median, d.annual_p10, d.annual_p25, d.annual_median, d.annual_p75, d.annual_p90, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.area_code, s.soc_code) s.*
    FROM stage.occupation_wage_row s
    ORDER BY s.area_code, s.soc_code, s.employment DESC NULLS LAST
) d
