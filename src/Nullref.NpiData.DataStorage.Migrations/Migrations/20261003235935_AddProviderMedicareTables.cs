using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003235935_AddProviderMedicareTables")]
public partial class AddProviderMedicareTables : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "provider_medicare_enrollment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false, collation: "ci_collation"),
                provider_type_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                provider_type_description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                enrollment_state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_medicare_enrollment", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_medicare_enrollment_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_opt_out",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                opt_out_effective_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                opt_out_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                specialty = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_opt_out", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_opt_out_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_order_referring",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                can_order_part_b = table.Column<bool>(type: "boolean", nullable: false),
                can_order_dme = table.Column<bool>(type: "boolean", nullable: false),
                can_order_home_health = table.Column<bool>(type: "boolean", nullable: false),
                can_order_power_mobility = table.Column<bool>(type: "boolean", nullable: false),
                can_order_hospice = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_order_referring", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_order_referring_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "provider_revocation",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                revocation_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                reason_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                reason_description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                reenrollment_bar_end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_revocation", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_revocation_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_medicare_enrollment_provider_id",
            table: "provider_medicare_enrollment",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderMedicareEnrollment_Id",
            table: "provider_medicare_enrollment",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_opt_out_provider_id",
            table: "provider_opt_out",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderOptOut_Id",
            table: "provider_opt_out",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_order_referring_provider_id",
            table: "provider_order_referring",
            column: "provider_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProviderOrderReferring_Id",
            table: "provider_order_referring",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_provider_revocation_provider_id",
            table: "provider_revocation",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderRevocation_Id",
            table: "provider_revocation",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "provider_medicare_enrollment");

        migrationBuilder.DropTable(
            name: "provider_opt_out");

        migrationBuilder.DropTable(
            name: "provider_order_referring");

        migrationBuilder.DropTable(
            name: "provider_revocation");
    }
}
