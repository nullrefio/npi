using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003141232_AddImportRunProviderCounts")]
public partial class AddImportRunProviderCounts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "total_providers",
            table: "import_run",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "individual_count",
            table: "import_run",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "organization_count",
            table: "import_run",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "total_providers",
            table: "import_run");

        migrationBuilder.DropColumn(
            name: "individual_count",
            table: "import_run");

        migrationBuilder.DropColumn(
            name: "organization_count",
            table: "import_run");
    }
}
