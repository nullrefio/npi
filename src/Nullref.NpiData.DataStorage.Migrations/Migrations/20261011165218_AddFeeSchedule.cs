using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddFeeSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fee_schedule_locality",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    carrier_number = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    locality_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fee_schedule_locality", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fee_schedule_locality_county",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    carrier_number = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    locality_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fee_schedule_locality_county", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "fee_schedule_rate",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    hcpcs_code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    modifier = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    carrier_number = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                    locality_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    non_facility_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    facility_amount = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    global_days = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_fee_schedule_rate", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_fee_schedule_locality_year_carrier_number_locality_code",
                table: "fee_schedule_locality",
                columns: new[] { "year", "carrier_number", "locality_code" });

            migrationBuilder.CreateIndex(
                name: "IX_FeeScheduleLocality_Id",
                table: "fee_schedule_locality",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_fee_schedule_locality_county_year_county_fips",
                table: "fee_schedule_locality_county",
                columns: new[] { "year", "county_fips" });

            migrationBuilder.CreateIndex(
                name: "IX_FeeScheduleLocalityCounty_Id",
                table: "fee_schedule_locality_county",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_fee_schedule_rate_year_hcpcs_code",
                table: "fee_schedule_rate",
                columns: new[] { "year", "hcpcs_code" });

            migrationBuilder.CreateIndex(
                name: "IX_FeeScheduleRate_Id",
                table: "fee_schedule_rate",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fee_schedule_locality");

            migrationBuilder.DropTable(
                name: "fee_schedule_locality_county");

            migrationBuilder.DropTable(
                name: "fee_schedule_rate");
        }
    }
}
