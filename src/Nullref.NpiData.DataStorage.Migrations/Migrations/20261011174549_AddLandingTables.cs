using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddLandingTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "landing_city",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    city_slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false, collation: "ci_collation"),
                    city_name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, collation: "ci_collation"),
                    county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                    county_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    split_by_county = table.Column<bool>(type: "boolean", nullable: false),
                    provider_count = table.Column<int>(type: "integer", nullable: false),
                    computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_landing_city", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "landing_specialty_area",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    city_slug = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false, collation: "ci_collation"),
                    provider_count = table.Column<int>(type: "integer", nullable: false),
                    computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_landing_specialty_area", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_landing_city_state_city_slug",
                table: "landing_city",
                columns: new[] { "state", "city_slug" });

            migrationBuilder.CreateIndex(
                name: "IX_LandingCity_Id",
                table: "landing_city",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_landing_specialty_area_state_city_slug",
                table: "landing_specialty_area",
                columns: new[] { "state", "city_slug" });

            migrationBuilder.CreateIndex(
                name: "ix_landing_specialty_area_taxonomy_code_state",
                table: "landing_specialty_area",
                columns: new[] { "taxonomy_code", "state" });

            migrationBuilder.CreateIndex(
                name: "IX_LandingSpecialtyArea_Id",
                table: "landing_specialty_area",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "landing_city");

            migrationBuilder.DropTable(
                name: "landing_specialty_area");
        }
    }
}
