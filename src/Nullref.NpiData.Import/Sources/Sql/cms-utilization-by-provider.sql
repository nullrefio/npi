-- Replaces provider_practice_summary as one snapshot (one row per provider; the data year is the run's --DataYear).
DELETE FROM public.provider_practice_summary
--;
INSERT INTO public.provider_practice_summary
    (id, provider_id, data_year, medicare_beneficiaries, medicare_services, medicare_payment_dollars, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.beneficiaries, d.services, d.payment_dollars, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id) m.provider_id, s.beneficiaries, s.services, s.payment_dollars
    FROM stage.summary_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.services DESC NULLS LAST, s.beneficiaries DESC NULLS LAST
) d
