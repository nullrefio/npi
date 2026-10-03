using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261003221632_AddImportRunSourceFields")]
public partial class AddImportRunSourceFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "source_as_of_date",
            table: "import_run",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "source_data_year",
            table: "import_run",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "source_url",
            table: "import_run",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true,
            collation: "ci_collation");

        migrationBuilder.AddColumn<int>(
            name: "unmatched",
            table: "import_run",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "source_as_of_date",
            table: "import_run");

        migrationBuilder.DropColumn(
            name: "source_data_year",
            table: "import_run");

        migrationBuilder.DropColumn(
            name: "source_url",
            table: "import_run");

        migrationBuilder.DropColumn(
            name: "unmatched",
            table: "import_run");
    }
}
