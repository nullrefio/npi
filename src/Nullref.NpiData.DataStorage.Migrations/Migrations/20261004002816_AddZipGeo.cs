using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004002816_AddZipGeo")]
public partial class AddZipGeo : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "zip_county",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                county_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                area_share = table.Column<double>(type: "numeric(18,4)", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_zip_county", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "zip_geo",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                state_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                resolved_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                is_resolved = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_zip_geo", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_zip_county_county_fips",
            table: "zip_county",
            column: "county_fips");

        migrationBuilder.CreateIndex(
            name: "ix_zip_county_zip5",
            table: "zip_county",
            column: "zip5",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ZipCounty_Id",
            table: "zip_county",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_zip_geo_latitude",
            table: "zip_geo",
            column: "latitude");

        migrationBuilder.CreateIndex(
            name: "ix_zip_geo_longitude",
            table: "zip_geo",
            column: "longitude");

        migrationBuilder.CreateIndex(
            name: "ix_zip_geo_zip5",
            table: "zip_geo",
            column: "zip5",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ZipGeo_Id",
            table: "zip_geo",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "zip_county");

        migrationBuilder.DropTable(
            name: "zip_geo");
    }
}
