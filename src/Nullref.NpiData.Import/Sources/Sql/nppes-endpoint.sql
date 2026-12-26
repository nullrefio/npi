-- Endpoint Reference File. Monthly file (@partial false): replaces every endpoint. Weekly file (@partial true): replaces the endpoints of the NPIs it lists.
-- The same type and address listed twice for one NPI is kept once.
DELETE FROM public.provider_endpoint WHERE NOT @partial OR provider_id IN (SELECT provider_id FROM npi_map)
--;
INSERT INTO public.provider_endpoint
    (id, provider_id, endpoint_type, endpoint_type_description, endpoint, description, use_code, use_description, is_affiliated, affiliation_name,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.endpoint_type, d.endpoint_type_description, d.endpoint, d.description, d.use_code, d.use_description, d.is_affiliated, d.affiliation_name,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.endpoint_type COLLATE "C", s.endpoint COLLATE "C") m.provider_id, s.endpoint_type, s.endpoint_type_description, s.endpoint, s.description,
           s.use_code, s.use_description, s.is_affiliated, s.affiliation_name
    FROM stage.endpoint_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.endpoint_type COLLATE "C", s.endpoint COLLATE "C"
) d
