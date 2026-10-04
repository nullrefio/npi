using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004012146_AddStateLicense")]
public partial class AddStateLicense : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "state_license",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                state_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                license_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                license_number_normalized = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                board = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                license_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                is_current = table.Column<bool>(type: "boolean", nullable: true),
                issue_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                expiration_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                has_public_discipline = table.Column<bool>(type: "boolean", nullable: true),
                discipline_summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_state_license", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_state_license_state_code_license_number_normalized",
            table: "state_license",
            columns: new[] { "state_code", "license_number_normalized" });

        migrationBuilder.CreateIndex(
            name: "IX_StateLicense_Id",
            table: "state_license",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "state_license");
    }
}
