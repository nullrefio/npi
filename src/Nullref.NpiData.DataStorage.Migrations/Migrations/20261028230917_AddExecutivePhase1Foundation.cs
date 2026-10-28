using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261028230917_AddExecutivePhase1Foundation")]
public partial class AddExecutivePhase1Foundation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "market_supply",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                provider_count = table.Column<int>(type: "integer", nullable: false),
                known_graduation_year_count = table.Column<int>(type: "integer", nullable: false),
                years0to9 = table.Column<int>(type: "integer", nullable: false),
                years10to19 = table.Column<int>(type: "integer", nullable: false),
                years20to29 = table.Column<int>(type: "integer", nullable: false),
                years30to39 = table.Column<int>(type: "integer", nullable: false),
                years40plus = table.Column<int>(type: "integer", nullable: false),
                new_npi_last90days = table.Column<int>(type: "integer", nullable: false),
                new_npi_last365days = table.Column<int>(type: "integer", nullable: false),
                billing_through_organization_count = table.Column<int>(type: "integer", nullable: false),
                computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_market_supply", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "provider_billing_organization",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                individual_enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                organization_enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                enrollment_state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_billing_organization", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "registration_month",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                entity_type = table.Column<int>(type: "integer", nullable: false),
                month = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                count = table.Column<int>(type: "integer", nullable: false),
                computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_registration_month", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_medicare_enrollment_enrollment_id",
            table: "provider_medicare_enrollment",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_market_supply_county_fips",
            table: "market_supply",
            column: "county_fips");

        migrationBuilder.CreateIndex(
            name: "ix_market_supply_taxonomy_code_county_fips",
            table: "market_supply",
            columns: new[] { "taxonomy_code", "county_fips" });

        migrationBuilder.CreateIndex(
            name: "IX_MarketSupply_Id",
            table: "market_supply",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_billing_organization_organization_provider_id",
            table: "provider_billing_organization",
            column: "organization_provider_id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_billing_organization_provider_id",
            table: "provider_billing_organization",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderBillingOrganization_Id",
            table: "provider_billing_organization",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_registration_month_taxonomy_code_state_entity_type_month",
            table: "registration_month",
            columns: new[] { "taxonomy_code", "state", "entity_type", "month" });

        migrationBuilder.CreateIndex(
            name: "IX_RegistrationMonth_Id",
            table: "registration_month",
            column: "id");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "market_supply");

        migrationBuilder.DropTable(
            name: "provider_billing_organization");

        migrationBuilder.DropTable(
            name: "registration_month");

        migrationBuilder.DropIndex(
            name: "ix_provider_medicare_enrollment_enrollment_id",
            table: "provider_medicare_enrollment");
    }
}
