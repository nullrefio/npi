-- Replaces the owners of the facility types the file contains. The type of a row is the type of its enrollment, so a row whose enrollment is not loaded is skipped.
-- Rows are matched to enrollments with COLLATE "C" on both sides (the stage columns are C, enrollment_id is ci_collation). One row per enrollment,
-- owner PAC ID and role code: the first by owner name.
DELETE FROM public.facility_owner WHERE facility_type IN (
    SELECT DISTINCT e.facility_type
    FROM stage.facility_owner_row s
    JOIN public.facility_enrollment e ON e.enrollment_id COLLATE "C" = s.enrollment_id)
--;
INSERT INTO public.facility_owner
    (id, enrollment_id, facility_type, owner_pac_id, owner_type, owner_name, owner_title, role_code, role, ownership_percent, association_date,
     is_holding_company, is_private_equity, is_reit, is_for_profit, is_non_profit, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.enrollment_id, d.facility_type, d.owner_pac_id, d.owner_type, d.owner_name, d.owner_title, d.role_code, d.role,
       d.ownership_percent::numeric(18,4), d.association_date, d.is_holding_company, d.is_private_equity, d.is_reit, d.is_for_profit, d.is_non_profit,
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.enrollment_id, s.owner_pac_id, s.role_code) s.*, e.facility_type
    FROM stage.facility_owner_row s
    JOIN public.facility_enrollment e ON e.enrollment_id COLLATE "C" = s.enrollment_id
    ORDER BY s.enrollment_id, s.owner_pac_id, s.role_code, s.owner_name
) d
