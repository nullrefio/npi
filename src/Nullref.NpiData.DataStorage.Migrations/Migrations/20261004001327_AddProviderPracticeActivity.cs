using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004001327_AddProviderPracticeActivity")]
public partial class AddProviderPracticeActivity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "provider_part_d_summary",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                data_year = table.Column<int>(type: "integer", nullable: false),
                claims = table.Column<int>(type: "integer", nullable: true),
                beneficiaries = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_part_d_summary", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_part_d_summary_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_practice_summary",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                data_year = table.Column<int>(type: "integer", nullable: false),
                medicare_beneficiaries = table.Column<int>(type: "integer", nullable: true),
                medicare_services = table.Column<long>(type: "bigint", nullable: true),
                medicare_payment_dollars = table.Column<long>(type: "bigint", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_practice_summary", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_practice_summary_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_top_service",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                data_year = table.Column<int>(type: "integer", nullable: false),
                rank = table.Column<int>(type: "integer", nullable: false),
                hcpcs_code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                services = table.Column<long>(type: "bigint", nullable: true),
                beneficiaries = table.Column<int>(type: "integer", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_top_service", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_top_service_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_part_d_summary_provider_id",
            table: "provider_part_d_summary",
            column: "provider_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProviderPartDSummary_Id",
            table: "provider_part_d_summary",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_practice_summary_provider_id",
            table: "provider_practice_summary",
            column: "provider_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProviderPracticeSummary_Id",
            table: "provider_practice_summary",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_top_service_hcpcs_code",
            table: "provider_top_service",
            column: "hcpcs_code");

        migrationBuilder.CreateIndex(
            name: "ix_provider_top_service_provider_id",
            table: "provider_top_service",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderTopService_Id",
            table: "provider_top_service",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "provider_part_d_summary");

        migrationBuilder.DropTable(
            name: "provider_practice_summary");

        migrationBuilder.DropTable(
            name: "provider_top_service");
    }
}
