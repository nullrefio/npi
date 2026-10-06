-- Replaces underserved_area as one snapshot (one row per MUA/P and county, the broadest geography wins).
DELETE FROM public.underserved_area
--;
INSERT INTO public.underserved_area
    (id, county_fips, mua_id, designation_type, status, score, is_rural, geography_level, name,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.county_fips, d.mua_id, d.designation_type, d.status, d.score::numeric(18,4), d.is_rural, d.geography_level, d.name,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.mua_id, s.county_fips) s.*
    FROM stage.underserved_area s
    ORDER BY s.mua_id, s.county_fips,
             CASE s.geography_level WHEN 'county' THEN 0 WHEN 'minor civil division' THEN 1 ELSE 2 END,
             s.score ASC NULLS LAST, s.name
) d
