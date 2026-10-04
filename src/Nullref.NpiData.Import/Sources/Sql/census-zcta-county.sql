-- Replaces zip_county as one snapshot (one county per ZIP).
DELETE FROM public.zip_county
--;
INSERT INTO public.zip_county
    (id, zip5, county_fips, county_name, area_share, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT DISTINCT ON (s.zip5) gen_random_uuid(), s.zip5, s.county_fips, s.county_name, s.area_share, @by, @now, @by, @now
FROM stage.zip_county_row s
ORDER BY s.zip5, s.area_share DESC NULLS LAST, s.county_fips
