-- Replaces facility340b_entity as one snapshot (a 340B ID appearing twice keeps its first row, in name order).
DELETE FROM public.facility340b_entity
--;
INSERT INTO public.facility340b_entity
    (id, entity340b_id, entity_type, name, address_line1, city, state, zip5, ccn, participating_since, terminated_date, contract_pharmacy_count,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.entity340b_id, d.entity_type, d.name, d.address_line1, d.city, d.state, d.zip5, d.ccn, d.participating_since, d.terminated_date, d.contract_pharmacy_count,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.entity340b_id) s.*
    FROM stage.facility340b_entity s
    ORDER BY s.entity340b_id, s.name
) d
