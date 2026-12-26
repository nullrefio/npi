-- Replaces the facility lookup as one snapshot (a CCN appearing twice keeps its first row).
DELETE FROM public.facility
--;
INSERT INTO public.facility
    (id, ccn, name, facility_type, hospital_type, ownership, address_line1, city, state, postal_code, phone, overall_star_rating,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.ccn, d.name, 1, d.hospital_type, d.ownership, d.address_line1, d.city, d.state, d.postal_code, d.phone, d.overall_star_rating,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.ccn) s.*
    FROM stage.facility s
    ORDER BY s.ccn, s.name
) d
