-- Replaces provider_facility_affiliation as one snapshot.
DELETE FROM public.provider_facility_affiliation
--;
INSERT INTO public.provider_facility_affiliation
    (id, provider_id, facility_type, facility_ccn, parent_ccn, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.facility_type, d.facility_ccn, d.parent_ccn, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.facility_ccn, s.facility_type)
           m.provider_id, s.facility_type, s.facility_ccn, s.parent_ccn
    FROM stage.facility_affiliation s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.facility_ccn, s.facility_type, s.parent_ccn NULLS LAST
) d
