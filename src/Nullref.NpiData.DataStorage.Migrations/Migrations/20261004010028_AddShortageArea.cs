using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004010028_AddShortageArea")]
public partial class AddShortageArea : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "shortage_area",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                hpsa_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                discipline = table.Column<int>(type: "integer", nullable: false),
                designation_type = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<int>(type: "integer", nullable: false),
                score = table.Column<int>(type: "integer", nullable: true),
                is_rural = table.Column<bool>(type: "boolean", nullable: true),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shortage_area", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_discipline",
            table: "shortage_area",
            column: "discipline");

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_hpsa_id_county_fips",
            table: "shortage_area",
            columns: new[] { "hpsa_id", "county_fips" });

        migrationBuilder.CreateIndex(
            name: "IX_ShortageArea_Id",
            table: "shortage_area",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "shortage_area");
    }
}
