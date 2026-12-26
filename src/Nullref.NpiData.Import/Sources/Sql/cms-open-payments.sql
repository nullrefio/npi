-- Replaces provider_industry_payment for the categories present in the staged rows (each file is one category; the others are left alone).
-- One row per provider and category; the program year is the one on the staged row.
DELETE FROM public.provider_industry_payment WHERE category IN (SELECT DISTINCT category FROM stage.payment_row)
--;
INSERT INTO public.provider_industry_payment
    (id, provider_id, category, program_year, total_dollars, payment_count, top_nature_of_payment, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, d.category, COALESCE(NULLIF(d.program_year, 0), (SELECT source_data_year FROM public.import_run WHERE id = @run_id)),
       d.total_dollars, d.payment_count, d.top_nature, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.category) m.provider_id, s.category, s.program_year, s.total_dollars, s.payment_count, s.top_nature
    FROM stage.payment_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.category, s.program_year DESC
) d
