-- Replaces provider_state_medicaid_exclusion for ONE state ({state} and {list} are replaced by the source with its own constants; the other states are left alone).
-- Exact NPI only: rows without a matching provider never reach the table. One row per provider, action, effective date and end date.
DELETE FROM public.provider_state_medicaid_exclusion WHERE state_code = {state}
--;
INSERT INTO public.provider_state_medicaid_exclusion
    (id, provider_id, state_code, list_name, action_text, effective_date, end_date, reinstatement_date,
     created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, {state}, {list}, d.action_text, d.effective_date, d.end_date, NULL, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.action_text COLLATE "C", s.effective_date, s.end_date)
           m.provider_id, s.action_text, s.effective_date, s.end_date
    FROM stage.state_medicaid_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.action_text COLLATE "C", s.effective_date, s.end_date
) d
