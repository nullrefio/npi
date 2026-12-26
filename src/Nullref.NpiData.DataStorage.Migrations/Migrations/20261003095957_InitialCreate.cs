using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003095957_InitialCreate")]
public partial class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:CollationDefinition:ci_collation", "en-u-ks-primary,en-u-ks-primary,icu,False");

        migrationBuilder.CreateTable(
            name: "import_run",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                file_name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "ci_collation"),
                file_kind = table.Column<int>(type: "integer", nullable: false),
                file_size_bytes = table.Column<long>(type: "bigint", nullable: false),
                started_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                finished_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                status = table.Column<int>(type: "integer", nullable: false),
                rows_read = table.Column<int>(type: "integer", nullable: false),
                inserted = table.Column<int>(type: "integer", nullable: false),
                updated = table.Column<int>(type: "integer", nullable: false),
                unchanged = table.Column<int>(type: "integer", nullable: false),
                rejected = table.Column<int>(type: "integer", nullable: false),
                message = table.Column<string>(type: "text", nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_import_run", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "taxonomy",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                grouping = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                classification = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "ci_collation"),
                specialization = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true, collation: "ci_collation"),
                display_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                section = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_taxonomy", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "import_run_error",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                row_number = table.Column<int>(type: "integer", nullable: false),
                npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_import_run_error", x => x.id);
                table.ForeignKey(
                    name: "fk_import_run_error_import_run_import_run_id",
                    column: x => x.import_run_id,
                    principalTable: "import_run",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                entity_type = table.Column<int>(type: "integer", nullable: false),
                last_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                first_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                middle_name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                name_suffix = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                organization_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                credential = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                credential_normalized = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                sex = table.Column<int>(type: "integer", nullable: false),
                other_last_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                other_first_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                other_name_type = table.Column<int>(type: "integer", nullable: true),
                practice_address_line1 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                practice_address_line2 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                practice_city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                practice_state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                practice_postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                practice_postal_code5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                practice_country_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                practice_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                mailing_address_line1 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                mailing_address_line2 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                mailing_city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                mailing_state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                mailing_postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                mailing_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                authorized_official_first_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                authorized_official_last_name = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                authorized_official_title = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true, collation: "ci_collation"),
                authorized_official_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                primary_taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                enumeration_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                last_update_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                certification_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                deactivation_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                reactivation_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                source_hash = table.Column<string>(type: "character varying(44)", maxLength: 44, nullable: false, collation: "ci_collation"),
                last_import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_import_run_last_import_run_id",
                    column: x => x.last_import_run_id,
                    principalTable: "import_run",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_taxonomy",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                slot = table.Column<int>(type: "integer", nullable: false),
                taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                license_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                license_state_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                is_primary = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_taxonomy", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_taxonomy_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_import_run_status",
            table: "import_run",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "IX_ImportRun_Id",
            table: "import_run",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_import_run_error_import_run_id",
            table: "import_run_error",
            column: "import_run_id");

        migrationBuilder.CreateIndex(
            name: "IX_ImportRunError_Id",
            table: "import_run_error",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_credential_normalized",
            table: "provider",
            column: "credential_normalized");

        migrationBuilder.CreateIndex(
            name: "ix_provider_deactivation_date",
            table: "provider",
            column: "deactivation_date");

        migrationBuilder.CreateIndex(
            name: "ix_provider_entity_type",
            table: "provider",
            column: "entity_type");

        migrationBuilder.CreateIndex(
            name: "IX_Provider_Id",
            table: "provider",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_last_import_run_id",
            table: "provider",
            column: "last_import_run_id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_last_name_first_name",
            table: "provider",
            columns: new[] { "last_name", "first_name" });

        migrationBuilder.CreateIndex(
            name: "ix_provider_last_update_date",
            table: "provider",
            column: "last_update_date");

        migrationBuilder.CreateIndex(
            name: "ix_provider_mailing_state_mailing_city",
            table: "provider",
            columns: new[] { "mailing_state", "mailing_city" });

        migrationBuilder.CreateIndex(
            name: "ix_provider_npi",
            table: "provider",
            column: "npi",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_provider_organization_name",
            table: "provider",
            column: "organization_name");

        migrationBuilder.CreateIndex(
            name: "ix_provider_practice_postal_code5",
            table: "provider",
            column: "practice_postal_code5");

        migrationBuilder.CreateIndex(
            name: "ix_provider_practice_state_practice_city",
            table: "provider",
            columns: new[] { "practice_state", "practice_city" });

        migrationBuilder.CreateIndex(
            name: "ix_provider_primary_taxonomy_code",
            table: "provider",
            column: "primary_taxonomy_code");

        migrationBuilder.CreateIndex(
            name: "ix_provider_taxonomy_license_state_code_license_number",
            table: "provider_taxonomy",
            columns: new[] { "license_state_code", "license_number" });

        migrationBuilder.CreateIndex(
            name: "ix_provider_taxonomy_provider_id",
            table: "provider_taxonomy",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_taxonomy_taxonomy_code",
            table: "provider_taxonomy",
            column: "taxonomy_code");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderTaxonomy_Id",
            table: "provider_taxonomy",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_taxonomy_code",
            table: "taxonomy",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Taxonomy_Id",
            table: "taxonomy",
            column: "id");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "import_run_error");

        migrationBuilder.DropTable(
            name: "provider_taxonomy");

        migrationBuilder.DropTable(
            name: "taxonomy");

        migrationBuilder.DropTable(
            name: "provider");

        migrationBuilder.DropTable(
            name: "import_run");
    }
}
