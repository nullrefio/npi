using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddMedicareSpecialtyTaxonomy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "medicare_specialty_taxonomy",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    medicare_specialty_code = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false, collation: "ci_collation"),
                    provider_supplier_type_description = table.Column<string>(type: "character varying(220)", maxLength: 220, nullable: false, collation: "ci_collation"),
                    taxonomy_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    taxonomy_description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_medicare_specialty_taxonomy", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_medicare_specialty_taxonomy_taxonomy_code_medicare_specialt",
                table: "medicare_specialty_taxonomy",
                columns: new[] { "taxonomy_code", "medicare_specialty_code" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicareSpecialtyTaxonomy_Id",
                table: "medicare_specialty_taxonomy",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "medicare_specialty_taxonomy");
        }
    }
}
