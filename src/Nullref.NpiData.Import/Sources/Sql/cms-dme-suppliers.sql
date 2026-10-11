-- Replaces medical_equipment_supplier and its categories as one snapshot (the categories first: ContextBase forces Restrict on the foreign key).
DELETE FROM public.medical_equipment_supplier_category
--;
DELETE FROM public.medical_equipment_supplier
--;
INSERT INTO public.medical_equipment_supplier
    (id, supplier_id, business_name, practice_name, address_line1, city, state, zip5, phone, accepts_assignment, participation_begin_date,
     specialties, latitude, longitude, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.supplier_id, d.business_name, d.practice_name, d.address_line1, d.city, d.state, d.zip5, d.phone, d.accepts_assignment,
       d.participation_begin_date, d.specialties, d.latitude, d.longitude, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.supplier_id) s.*
    FROM stage.dme_supplier s
    ORDER BY s.supplier_id, s.business_name
) d
--;
INSERT INTO public.medical_equipment_supplier_category
    (id, supplier_id, category, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), p.id, c.category, @by, @now, @by, @now
FROM (SELECT DISTINCT supplier_id, category FROM stage.dme_supplier_category) c
JOIN public.medical_equipment_supplier p ON p.supplier_id COLLATE "C" = c.supplier_id COLLATE "C"
