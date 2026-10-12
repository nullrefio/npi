using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderMipsScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "provider_mips_score",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    performance_year = table.Column<int>(type: "integer", nullable: false),
                    reporting_source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                    org_pac_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                    final_score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    quality_score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    promoting_interoperability_score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    improvement_activities_score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    cost_score = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_mips_score", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_mips_score_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_provider_mips_score_provider_id",
                table: "provider_mips_score",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderMipsScore_Id",
                table: "provider_mips_score",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_mips_score");
        }
    }
}
