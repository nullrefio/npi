using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddFacilityEnrollmentAndOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "facility_enrollment",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                    facility_type = table.Column<int>(type: "integer", nullable: false),
                    provider_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true, collation: "ci_collation"),
                    ccn = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                    npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    pac_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    organization_name = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: false, collation: "ci_collation"),
                    doing_business_as = table.Column<string>(type: "character varying(70)", maxLength: 70, nullable: true, collation: "ci_collation"),
                    organization_structure = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true, collation: "ci_collation"),
                    enrollment_state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facility_enrollment", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "facility_owner",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                    facility_type = table.Column<int>(type: "integer", nullable: false),
                    owner_pac_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    owner_type = table.Column<int>(type: "integer", nullable: false),
                    owner_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                    owner_title = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                    role_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    role = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, collation: "ci_collation"),
                    ownership_percent = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    association_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_holding_company = table.Column<bool>(type: "boolean", nullable: true),
                    is_private_equity = table.Column<bool>(type: "boolean", nullable: true),
                    is_reit = table.Column<bool>(type: "boolean", nullable: true),
                    is_for_profit = table.Column<bool>(type: "boolean", nullable: true),
                    is_non_profit = table.Column<bool>(type: "boolean", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_facility_owner", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_facility_enrollment_ccn",
                table: "facility_enrollment",
                column: "ccn");

            migrationBuilder.CreateIndex(
                name: "ix_facility_enrollment_enrollment_id",
                table: "facility_enrollment",
                column: "enrollment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_facility_enrollment_facility_type",
                table: "facility_enrollment",
                column: "facility_type");

            migrationBuilder.CreateIndex(
                name: "ix_facility_enrollment_npi",
                table: "facility_enrollment",
                column: "npi");

            migrationBuilder.CreateIndex(
                name: "ix_facility_enrollment_pac_id",
                table: "facility_enrollment",
                column: "pac_id");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityEnrollment_Id",
                table: "facility_enrollment",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_facility_owner_enrollment_id",
                table: "facility_owner",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "ix_facility_owner_facility_type",
                table: "facility_owner",
                column: "facility_type");

            migrationBuilder.CreateIndex(
                name: "ix_facility_owner_owner_pac_id",
                table: "facility_owner",
                column: "owner_pac_id");

            migrationBuilder.CreateIndex(
                name: "IX_FacilityOwner_Id",
                table: "facility_owner",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facility_enrollment");

            migrationBuilder.DropTable(
                name: "facility_owner");
        }
    }
}
