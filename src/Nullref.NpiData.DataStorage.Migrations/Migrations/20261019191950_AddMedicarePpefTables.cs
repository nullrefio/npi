using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261019191950_AddMedicarePpefTables")]
public partial class AddMedicarePpefTables : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "medicare_additional_npi",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_medicare_additional_npi", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "medicare_enrollment_location",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_medicare_enrollment_location", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "medicare_enrollment_specialty",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                provider_type_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                provider_type_description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_medicare_enrollment_specialty", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "medicare_reassignment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                individual_enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                receiving_enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_medicare_reassignment", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_medicare_additional_npi_enrollment_id",
            table: "medicare_additional_npi",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_additional_npi_npi",
            table: "medicare_additional_npi",
            column: "npi");

        migrationBuilder.CreateIndex(
            name: "IX_MedicareAdditionalNpi_Id",
            table: "medicare_additional_npi",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_enrollment_location_enrollment_id",
            table: "medicare_enrollment_location",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_enrollment_location_zip5",
            table: "medicare_enrollment_location",
            column: "zip5");

        migrationBuilder.CreateIndex(
            name: "IX_MedicareEnrollmentLocation_Id",
            table: "medicare_enrollment_location",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_enrollment_specialty_enrollment_id",
            table: "medicare_enrollment_specialty",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_enrollment_specialty_provider_type_code",
            table: "medicare_enrollment_specialty",
            column: "provider_type_code");

        migrationBuilder.CreateIndex(
            name: "IX_MedicareEnrollmentSpecialty_Id",
            table: "medicare_enrollment_specialty",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_reassignment_individual_enrollment_id",
            table: "medicare_reassignment",
            column: "individual_enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_medicare_reassignment_receiving_enrollment_id",
            table: "medicare_reassignment",
            column: "receiving_enrollment_id");

        migrationBuilder.CreateIndex(
            name: "IX_MedicareReassignment_Id",
            table: "medicare_reassignment",
            column: "id");
    }
}
