-- Replaces provider_clinician_profile and provider_group_affiliation as one snapshot. Runs in one transaction after npi_map exists.
-- Rows of one clinician are collapsed in file order: the first non-empty value of each field wins (conflicts are counted by the importer).
DELETE FROM public.provider_group_affiliation
--;
DELETE FROM public.provider_clinician_profile
--;
INSERT INTO public.provider_clinician_profile
    (id, provider_id, pac_id, medical_school, graduation_year, primary_specialty, secondary_specialties, offers_telehealth, accepts_medicare_assignment,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), m.provider_id,
       (array_agg(s.pac_id ORDER BY s.row_no) FILTER (WHERE s.pac_id IS NOT NULL))[1],
       (array_agg(s.medical_school ORDER BY s.row_no) FILTER (WHERE s.medical_school IS NOT NULL))[1],
       (array_agg(s.graduation_year ORDER BY s.row_no) FILTER (WHERE s.graduation_year IS NOT NULL))[1],
       (array_agg(s.primary_specialty ORDER BY s.row_no) FILTER (WHERE s.primary_specialty IS NOT NULL))[1],
       (array_agg(s.secondary_specialties ORDER BY s.row_no) FILTER (WHERE s.secondary_specialties IS NOT NULL))[1],
       bool_or(s.offers_telehealth),
       CASE WHEN bool_or(s.ind_assignment = 1) THEN 1 WHEN bool_or(s.ind_assignment = 2) THEN 2 ELSE 0 END,
       @by, @now, @by, @now
FROM stage.clinician_row s
JOIN npi_map m ON m.npi = s.npi
GROUP BY m.provider_id
HAVING (array_agg(s.pac_id ORDER BY s.row_no) FILTER (WHERE s.pac_id IS NOT NULL))[1] IS NOT NULL
--;
INSERT INTO public.provider_group_affiliation
    (id, provider_id, group_pac_id, group_name, group_member_count, address_line1, address_line2, city, state, postal_code, phone, accepts_medicare_assignment,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.group_pac_id, d.group_name, d.group_member_count, d.address_line1, d.address_line2, d.city, d.state, d.postal_code, d.phone, d.group_assignment,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.group_pac_id, s.group_name, s.address_line1, s.postal_code)
           m.provider_id, s.group_pac_id, s.group_name, s.group_member_count, s.address_line1, s.address_line2, s.city, s.state, s.postal_code, s.phone, s.group_assignment
    FROM stage.clinician_row s
    JOIN npi_map m ON m.npi = s.npi
    WHERE s.group_pac_id IS NOT NULL OR s.group_name IS NOT NULL
    ORDER BY m.provider_id, s.group_pac_id, s.group_name, s.address_line1, s.postal_code, s.row_no
) d
