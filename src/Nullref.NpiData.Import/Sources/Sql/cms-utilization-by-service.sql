-- Replaces provider_top_service as one snapshot: the ten most frequent codes per provider. The importer already reduced each NPI's rows; this
-- adds up the codes again if an NPI was staged in several runs of rows (an unsorted file), then ranks by services and keeps ten.
DELETE FROM public.provider_top_service
--;
INSERT INTO public.provider_top_service
    (id, provider_id, data_year, rank, hcpcs_code, description, services, beneficiaries, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), r.provider_id, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), r.rn, r.hcpcs_code, COALESCE(r.description, r.hcpcs_code), r.services, r.beneficiaries, @by, @now, @by, @now
FROM (
    SELECT g.provider_id, g.hcpcs_code, g.description, g.services, g.beneficiaries,
           row_number() OVER (PARTITION BY g.provider_id ORDER BY g.services DESC, g.hcpcs_code)::int AS rn
    FROM (
        SELECT m.provider_id, s.hcpcs_code,
               (array_agg(s.description) FILTER (WHERE s.description IS NOT NULL))[1] AS description,
               sum(s.services) AS services,
               CASE WHEN count(*) = 1 THEN max(s.beneficiaries) END AS beneficiaries
        FROM stage.service_row s
        JOIN npi_map m ON m.npi = s.npi
        GROUP BY m.provider_id, s.hcpcs_code
    ) g
) r
WHERE r.rn <= 10
