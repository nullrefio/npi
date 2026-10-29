using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261029000430_AddStaffingAndFinances")]
public partial class AddStaffingAndFinances : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "hospital_cost_report",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                report_record_number = table.Column<long>(type: "bigint", nullable: false),
                file_year = table.Column<int>(type: "integer", nullable: false),
                fiscal_year_begin = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                fiscal_year_end = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                provider_type_code = table.Column<int>(type: "integer", nullable: true),
                type_of_control_code = table.Column<int>(type: "integer", nullable: true),
                is_rural = table.Column<bool>(type: "boolean", nullable: true),
                beds = table.Column<int>(type: "integer", nullable: true),
                fte_employees = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                intern_resident_fte = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                total_salaries = table.Column<long>(type: "bigint", nullable: true),
                contract_labor_direct_patient_care = table.Column<long>(type: "bigint", nullable: true),
                total_patient_revenue = table.Column<long>(type: "bigint", nullable: true),
                net_patient_revenue = table.Column<long>(type: "bigint", nullable: true),
                net_income = table.Column<long>(type: "bigint", nullable: true),
                total_costs = table.Column<long>(type: "bigint", nullable: true),
                uncompensated_care_cost = table.Column<long>(type: "bigint", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_hospital_cost_report", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "nursing_home_profile",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                ownership_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                certified_beds = table.Column<int>(type: "integer", nullable: true),
                chain_id = table.Column<int>(type: "integer", nullable: true),
                chain_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                chain_facility_count = table.Column<int>(type: "integer", nullable: true),
                overall_rating = table.Column<int>(type: "integer", nullable: true),
                staffing_rating = table.Column<int>(type: "integer", nullable: true),
                total_nurse_hours_per_resident_day = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                total_nursing_turnover = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                rn_turnover = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                administrators_left = table.Column<int>(type: "integer", nullable: true),
                changed_ownership_last12months = table.Column<bool>(type: "boolean", nullable: true),
                processing_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_nursing_home_profile", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "nursing_home_staffing",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                quarter = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                days_reported = table.Column<int>(type: "integer", nullable: false),
                mean_census = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                rn_employee_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                rn_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                lpn_employee_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                lpn_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                aide_employee_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                aide_contract_hours = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_nursing_home_staffing", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_hospital_cost_report_ccn",
            table: "hospital_cost_report",
            column: "ccn",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_HospitalCostReport_Id",
            table: "hospital_cost_report",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_profile_ccn",
            table: "nursing_home_profile",
            column: "ccn",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_profile_chain_id",
            table: "nursing_home_profile",
            column: "chain_id");

        migrationBuilder.CreateIndex(
            name: "IX_NursingHomeProfile_Id",
            table: "nursing_home_profile",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_nursing_home_staffing_ccn_quarter",
            table: "nursing_home_staffing",
            columns: new[] { "ccn", "quarter" });

        migrationBuilder.CreateIndex(
            name: "IX_NursingHomeStaffing_Id",
            table: "nursing_home_staffing",
            column: "id");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "hospital_cost_report");

        migrationBuilder.DropTable(
            name: "nursing_home_profile");

        migrationBuilder.DropTable(
            name: "nursing_home_staffing");
    }
}
