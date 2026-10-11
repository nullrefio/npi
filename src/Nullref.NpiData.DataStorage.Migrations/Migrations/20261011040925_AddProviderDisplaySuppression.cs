using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderDisplaySuppression : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "provider_display_suppression",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    suppress_practice_address = table.Column<bool>(type: "boolean", nullable: false),
                    suppress_mailing_address = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, collation: "ci_collation"),
                    requested_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    reviewed_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_display_suppression", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_display_suppression_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_provider_display_suppression_provider_id",
                table: "provider_display_suppression",
                column: "provider_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderDisplaySuppression_Id",
                table: "provider_display_suppression",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_display_suppression");
        }
    }
}
