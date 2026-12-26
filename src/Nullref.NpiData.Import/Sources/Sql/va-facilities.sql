-- Replaces va_facility as one snapshot (an id appearing twice keeps its first row, in name order).
DELETE FROM public.va_facility
--;
INSERT INTO public.va_facility
    (id, va_facility_id, name, classification, address_line1, city, state, zip5, phone, latitude, longitude, services,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.va_facility_id, d.name, d.classification, d.address_line1, d.city, d.state, d.zip5, d.phone, d.latitude, d.longitude, d.services,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.va_facility_id) s.*
    FROM stage.va_facility s
    ORDER BY s.va_facility_id, s.name
) d
