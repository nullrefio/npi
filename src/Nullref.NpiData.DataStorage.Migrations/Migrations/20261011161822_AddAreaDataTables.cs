using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddAreaDataTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "area_demographics",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    geography_type = table.Column<int>(type: "integer", nullable: false),
                    geography_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    survey_year = table.Column<int>(type: "integer", nullable: false),
                    area_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                    population = table.Column<int>(type: "integer", nullable: true),
                    median_age = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    percent65plus = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    median_household_income = table.Column<int>(type: "integer", nullable: true),
                    percent_uninsured = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    percent_with_disability = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    percent_non_english_at_home = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_area_demographics", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "area_provider_supply",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    taxonomy_group = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                    provider_count = table.Column<int>(type: "integer", nullable: false),
                    per100k = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_area_provider_supply", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "county_cbsa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    cbsa_code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    cbsa_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                    metro_type = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_county_cbsa", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "occupation_wage",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    area_code = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false, collation: "ci_collation"),
                    area_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                    soc_code = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false, collation: "ci_collation"),
                    occupation_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                    employment = table.Column<int>(type: "integer", nullable: true),
                    hourly_median = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    annual_p10 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    annual_p25 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    annual_median = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    annual_p75 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    annual_p90 = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_occupation_wage", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_area_demographics_geography_type_geography_code",
                table: "area_demographics",
                columns: new[] { "geography_type", "geography_code" });

            migrationBuilder.CreateIndex(
                name: "IX_AreaDemographics_Id",
                table: "area_demographics",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_area_provider_supply_county_fips_taxonomy_group",
                table: "area_provider_supply",
                columns: new[] { "county_fips", "taxonomy_group" });

            migrationBuilder.CreateIndex(
                name: "IX_AreaProviderSupply_Id",
                table: "area_provider_supply",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_county_cbsa_cbsa_code",
                table: "county_cbsa",
                column: "cbsa_code");

            migrationBuilder.CreateIndex(
                name: "ix_county_cbsa_county_fips",
                table: "county_cbsa",
                column: "county_fips",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CountyCbsa_Id",
                table: "county_cbsa",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_occupation_wage_area_code_soc_code",
                table: "occupation_wage",
                columns: new[] { "area_code", "soc_code" });

            migrationBuilder.CreateIndex(
                name: "IX_OccupationWage_Id",
                table: "occupation_wage",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "area_demographics");

            migrationBuilder.DropTable(
                name: "area_provider_supply");

            migrationBuilder.DropTable(
                name: "county_cbsa");

            migrationBuilder.DropTable(
                name: "occupation_wage");
        }
    }
}
