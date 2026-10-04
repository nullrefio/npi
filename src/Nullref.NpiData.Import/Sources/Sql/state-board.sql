-- Replaces state_license for the states present in the staged rows (each board file is one state; the others are left alone).
-- A repeated state, normalised number and licence type keeps the row with the latest expiry.
DELETE FROM public.state_license WHERE state_code IN (SELECT DISTINCT state_code COLLATE "ci_collation" FROM stage.state_license_row)
--;
INSERT INTO public.state_license
    (id, state_code, license_number, license_number_normalized, board, license_type, status, issue_date, expiration_date, has_public_discipline, discipline_summary,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.state_code, d.license_number, d.license_number_normalized, d.board, d.license_type, d.status, d.issue_date, d.expiration_date,
       d.has_public_discipline, d.discipline_summary, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.state_code, s.license_number_normalized, s.license_type) s.*
    FROM stage.state_license_row s
    ORDER BY s.state_code, s.license_number_normalized, s.license_type, s.expiration_date DESC NULLS LAST, s.license_number
) d
