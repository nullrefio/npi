using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004013641_ReorderShortageAreaIndex")]
public partial class ReorderShortageAreaIndex : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_shortage_area_hpsa_id_county_fips",
            table: "shortage_area");

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_county_fips_hpsa_id",
            table: "shortage_area",
            columns: new[] { "county_fips", "hpsa_id" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_shortage_area_county_fips_hpsa_id",
            table: "shortage_area");

        migrationBuilder.CreateIndex(
            name: "ix_shortage_area_hpsa_id_county_fips",
            table: "shortage_area",
            columns: new[] { "hpsa_id", "county_fips" });
    }
}
