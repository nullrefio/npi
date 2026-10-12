-- Practice Location Reference File. Monthly file (@partial false): replaces every secondary location. Weekly file (@partial true): replaces the locations of
-- the NPIs it lists. Ordinal is the row's position among the provider's rows in the file.
DELETE FROM public.provider_practice_location WHERE NOT @partial OR provider_id IN (SELECT provider_id FROM npi_map)
--;
INSERT INTO public.provider_practice_location
    (id, provider_id, ordinal, address_line1, address_line2, city, state, postal_code, postal_code5, country_code, phone, phone_extension,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), m.provider_id, row_number() OVER (PARTITION BY s.npi ORDER BY s.file_row)::int,
       s.address_line1, s.address_line2, s.city, s.state, s.postal_code, s.postal_code5, s.country_code, s.phone, s.phone_extension,
       @by, @now, @by, @now
FROM stage.practice_location_row s
JOIN npi_map m ON m.npi = s.npi
