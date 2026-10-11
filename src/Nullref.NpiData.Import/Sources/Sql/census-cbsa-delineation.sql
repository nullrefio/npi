-- Replaces county_cbsa as one snapshot (one CBSA per county; a repeated county keeps the central listing).
DELETE FROM public.county_cbsa
--;
INSERT INTO public.county_cbsa
    (id, county_fips, cbsa_code, cbsa_title, metro_type, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT DISTINCT ON (s.county_fips) gen_random_uuid(), s.county_fips, s.cbsa_code, s.cbsa_title, s.metro_type, @by, @now, @by, @now
FROM stage.county_cbsa_row s
ORDER BY s.county_fips, s.is_central DESC, s.cbsa_code
