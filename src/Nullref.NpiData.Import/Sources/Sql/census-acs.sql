-- Replaces area_demographics as one snapshot (the survey year is the run's --DataYear). One row per geography.
DELETE FROM public.area_demographics
--;
INSERT INTO public.area_demographics
    (id, geography_type, geography_code, survey_year, area_name, population, median_age, percent65plus, median_household_income,
     percent_uninsured, percent_with_disability, percent_non_english_at_home, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.geography_type, d.geography_code, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.area_name,
       d.population, d.median_age, d.percent65plus, d.median_household_income, d.percent_uninsured, d.percent_with_disability,
       d.percent_non_english_at_home, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.geography_type, s.geography_code) s.*
    FROM stage.area_demographics_row s
    ORDER BY s.geography_type, s.geography_code, s.population DESC NULLS LAST
) d
