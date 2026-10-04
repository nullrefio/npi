-- Replaces shortage_area for the disciplines present in the staged rows (a per-discipline file leaves the others alone).
DELETE FROM public.shortage_area WHERE discipline IN (SELECT DISTINCT discipline FROM stage.shortage_area)
--;
INSERT INTO public.shortage_area
    (id, hpsa_id, county_fips, discipline, designation_type, status, score, is_rural, name,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.hpsa_id, d.county_fips, d.discipline, d.designation_type, d.status, d.score, d.is_rural, d.name,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.hpsa_id, s.county_fips) s.*
    FROM stage.shortage_area s
    ORDER BY s.hpsa_id, s.county_fips, s.score DESC NULLS LAST, s.name
) d
