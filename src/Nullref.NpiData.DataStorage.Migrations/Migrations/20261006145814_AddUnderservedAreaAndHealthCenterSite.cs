using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261006145814_AddUnderservedAreaAndHealthCenterSite")]
public partial class AddUnderservedAreaAndHealthCenterSite : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "health_center_site",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                site_id = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                grantee_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                site_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                address_line1 = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_health_center_site", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "underserved_area",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                county_fips = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false, collation: "ci_collation"),
                mua_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                designation_type = table.Column<int>(type: "integer", nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                is_rural = table.Column<bool>(type: "boolean", nullable: true),
                geography_level = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "ci_collation"),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_underserved_area", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_health_center_site_site_id",
            table: "health_center_site",
            column: "site_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_health_center_site_state",
            table: "health_center_site",
            column: "state");

        migrationBuilder.CreateIndex(
            name: "ix_health_center_site_zip5",
            table: "health_center_site",
            column: "zip5");

        migrationBuilder.CreateIndex(
            name: "IX_HealthCenterSite_Id",
            table: "health_center_site",
            column: "id");

        migrationBuilder.CreateIndex(
            name: "ix_underserved_area_county_fips_mua_id",
            table: "underserved_area",
            columns: new[] { "county_fips", "mua_id" });

        migrationBuilder.CreateIndex(
            name: "IX_UnderservedArea_Id",
            table: "underserved_area",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "health_center_site");

        migrationBuilder.DropTable(
            name: "underserved_area");
    }
}
