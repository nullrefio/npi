-- Other Name Reference File. Monthly file (@partial false): replaces every additional name. Weekly file (@partial true): replaces the names of the NPIs it lists.
-- The same name and type listed twice for one NPI is kept once.
DELETE FROM public.provider_other_name WHERE NOT @partial OR provider_id IN (SELECT provider_id FROM npi_map)
--;
INSERT INTO public.provider_other_name
    (id, provider_id, name, name_type, created_date, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.name, d.name_type, d.created_date, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.name COLLATE "C", s.name_type) m.provider_id, s.name, s.name_type, s.created_date
    FROM stage.other_name_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.name COLLATE "C", s.name_type, s.created_date DESC NULLS LAST
) d
