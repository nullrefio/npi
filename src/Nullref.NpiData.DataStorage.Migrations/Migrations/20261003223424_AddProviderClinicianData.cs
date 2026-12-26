using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003223424_AddProviderClinicianData")]
public partial class AddProviderClinicianData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "facility",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                facility_type = table.Column<int>(type: "integer", nullable: false),
                hospital_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                ownership = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                address_line1 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                overall_star_rating = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_facility", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "provider_clinician_profile",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                pac_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                medical_school = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                graduation_year = table.Column<int>(type: "integer", nullable: true),
                primary_specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                secondary_specialties = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true, collation: "ci_collation"),
                offers_telehealth = table.Column<bool>(type: "boolean", nullable: true),
                accepts_medicare_assignment = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_clinician_profile", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_clinician_profile_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_facility_affiliation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                facility_type = table.Column<int>(type: "integer", nullable: false),
                facility_ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false, collation: "ci_collation"),
                parent_ccn = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_facility_affiliation", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_facility_affiliation_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_group_affiliation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                group_pac_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                group_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                group_member_count = table.Column<int>(type: "integer", nullable: true),
                address_line1 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                address_line2 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                accepts_medicare_assignment = table.Column<int>(type: "integer", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_group_affiliation", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_group_affiliation_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_facility_ccn",
            table: "facility",
            column: "ccn",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_facility_facility_type",
            table: "facility",
            column: "facility_type");

        migrationBuilder.CreateIndex(
            name: "IX_Facility_Id",
            table: "facility",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_facility_state",
            table: "facility",
            column: "state");

        migrationBuilder.CreateIndex(
            name: "ix_provider_clinician_profile_graduation_year",
            table: "provider_clinician_profile",
            column: "graduation_year");

        migrationBuilder.CreateIndex(
            name: "ix_provider_clinician_profile_provider_id",
            table: "provider_clinician_profile",
            column: "provider_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProviderClinicianProfile_Id",
            table: "provider_clinician_profile",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_facility_affiliation_facility_ccn_facility_type",
            table: "provider_facility_affiliation",
            columns: new[] { "facility_ccn", "facility_type" });

        migrationBuilder.CreateIndex(
            name: "ix_provider_facility_affiliation_provider_id",
            table: "provider_facility_affiliation",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderFacilityAffiliation_Id",
            table: "provider_facility_affiliation",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_group_affiliation_group_pac_id",
            table: "provider_group_affiliation",
            column: "group_pac_id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_group_affiliation_provider_id",
            table: "provider_group_affiliation",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderGroupAffiliation_Id",
            table: "provider_group_affiliation",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "facility");

        migrationBuilder.DropTable(
            name: "provider_clinician_profile");

        migrationBuilder.DropTable(
            name: "provider_facility_affiliation");

        migrationBuilder.DropTable(
            name: "provider_group_affiliation");
    }
}
