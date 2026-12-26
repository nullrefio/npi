using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderStateMedicaidExclusion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "provider_state_medicaid_exclusion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "ci_collation"),
                    list_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                    action_text = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "ci_collation"),
                    effective_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    end_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    reinstatement_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_state_medicaid_exclusion", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_state_medicaid_exclusion_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_provider_state_medicaid_exclusion_provider_id",
                table: "provider_state_medicaid_exclusion",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_state_medicaid_exclusion_state_code",
                table: "provider_state_medicaid_exclusion",
                column: "state_code");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderStateMedicaidExclusion_Id",
                table: "provider_state_medicaid_exclusion",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_state_medicaid_exclusion");
        }
    }
}
