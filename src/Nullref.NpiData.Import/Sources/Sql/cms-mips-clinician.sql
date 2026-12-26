-- Replaces provider_mips_score as one snapshot (one row per provider, reporting source and organization; the performance year is the run's --DataYear).
DELETE FROM public.provider_mips_score
--;
INSERT INTO public.provider_mips_score
    (id, provider_id, performance_year, reporting_source, org_pac_id, final_score, quality_score, promoting_interoperability_score,
     improvement_activities_score, cost_score, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.provider_id, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.reporting_source, d.org_pac_id,
       d.final_score::numeric(18,4), d.quality_score::numeric(18,4), d.pi_score::numeric(18,4), d.ia_score::numeric(18,4), d.cost_score::numeric(18,4),
       @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (m.provider_id, s.reporting_source, COALESCE(s.org_pac_id, '')) m.provider_id, s.*
    FROM stage.mips_row s
    JOIN npi_map m ON m.npi = s.npi
    ORDER BY m.provider_id, s.reporting_source, COALESCE(s.org_pac_id, ''), s.final_score DESC NULLS LAST
) d
