-- Replaces hospital_cost_report as one snapshot, one report per CCN: the latest fiscal year end, then the longest period, then the highest record number.
-- The file year is the run's --DataYear (the fiscal years of the reports in a file are not the file year).
DELETE FROM public.hospital_cost_report
--;
INSERT INTO public.hospital_cost_report
    (id, ccn, report_record_number, file_year, fiscal_year_begin, fiscal_year_end, provider_type_code, type_of_control_code, is_rural, beds, fte_employees,
     intern_resident_fte, total_salaries, contract_labor_direct_patient_care, total_patient_revenue, net_patient_revenue, net_income, total_costs,
     uncompensated_care_cost, created_by, created_timestamp, modified_by, modified_timestamp)
SELECT gen_random_uuid(), d.ccn, d.report_record_number, (SELECT source_data_year FROM public.import_run WHERE id = @run_id), d.fiscal_year_begin, d.fiscal_year_end,
       d.provider_type_code, d.type_of_control_code, d.is_rural, d.beds, d.fte_employees, d.intern_resident_fte, d.total_salaries, d.contract_labor,
       d.total_patient_revenue, d.net_patient_revenue, d.net_income, d.total_costs, d.uncompensated_care, @by, @now, @by, @now
FROM (
    SELECT DISTINCT ON (s.ccn) s.*
    FROM stage.cost_report_row s
    ORDER BY s.ccn, s.fiscal_year_end DESC, (s.fiscal_year_end - s.fiscal_year_begin) DESC, s.report_record_number DESC
) d
