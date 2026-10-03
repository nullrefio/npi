using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003233333_AddProviderExclusion")]
public partial class AddProviderExclusion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "provider_exclusion",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                exclusion_type_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                exclusion_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                reinstatement_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                waiver_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                waiver_state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                listed_general = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                listed_specialty = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_exclusion", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_exclusion_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_exclusion_provider_id",
            table: "provider_exclusion",
            column: "provider_id");

        migrationBuilder.CreateIndex(
            name: "IX_ProviderExclusion_Id",
            table: "provider_exclusion",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "provider_exclusion");
    }
}
