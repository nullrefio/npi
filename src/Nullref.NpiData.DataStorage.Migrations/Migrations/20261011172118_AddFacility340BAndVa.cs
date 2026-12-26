using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddFacility340BAndVa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "facility340b_entity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity340b_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                    entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, collation: "ci_collation"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                    address_line1 = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                    ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true, collation: "ci_collation"),
                    participating_since = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    terminated_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    contract_pharmacy_count = table.Column<int>(type: "integer", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facility340b_entity", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "va_facility",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    va_facility_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                    classification = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    address_line1 = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                    latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                    longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                    services = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_va_facility", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facility340b_entity_ccn",
                table: "facility340b_entity",
                column: "ccn");

            migrationBuilder.CreateIndex(
                name: "ix_facility340b_entity_entity340b_id",
                table: "facility340b_entity",
                column: "entity340b_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_facility340b_entity_state",
                table: "facility340b_entity",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "ix_facility340b_entity_zip5",
                table: "facility340b_entity",
                column: "zip5");

            migrationBuilder.CreateIndex(
                name: "IX_Facility340BEntity_Id",
                table: "facility340b_entity",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_va_facility_state",
                table: "va_facility",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "ix_va_facility_va_facility_id",
                table: "va_facility",
                column: "va_facility_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_va_facility_zip5",
                table: "va_facility",
                column: "zip5");

            migrationBuilder.CreateIndex(
                name: "IX_VaFacility_Id",
                table: "va_facility",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facility340b_entity");

            migrationBuilder.DropTable(
                name: "va_facility");
        }
    }
}
