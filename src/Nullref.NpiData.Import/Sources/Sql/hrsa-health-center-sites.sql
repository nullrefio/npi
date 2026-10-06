-- Replaces health_center_site as one snapshot.
DELETE FROM public.health_center_site
--;
INSERT INTO public.health_center_site
    (id, site_id, name, grantee_name, site_type, address_line1, city, state, zip5, phone, latitude, longitude,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.site_id, d.name, d.grantee_name, d.site_type, d.address_line1, d.city, d.state, d.zip5, d.phone, d.latitude, d.longitude,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.site_id) s.*
    FROM stage.health_center_site s
    ORDER BY s.site_id, s.name
) d
