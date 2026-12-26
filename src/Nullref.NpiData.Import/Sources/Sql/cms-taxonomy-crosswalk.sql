-- Replaces medicare_specialty_taxonomy as one snapshot (one row per specialty code and taxonomy code; a repeated pair keeps the first type description).
DELETE FROM public.medicare_specialty_taxonomy
--;
INSERT INTO public.medicare_specialty_taxonomy
    (id, medicare_specialty_code, provider_supplier_type_description, taxonomy_code, taxonomy_description,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.medicare_specialty_code, d.provider_supplier_type_description, d.taxonomy_code, d.taxonomy_description, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.medicare_specialty_code, s.taxonomy_code) s.*
    FROM stage.taxonomy_crosswalk s
    ORDER BY s.medicare_specialty_code, s.taxonomy_code, s.provider_supplier_type_description COLLATE "C"
) d
