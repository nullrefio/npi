using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "provider_change",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    npi = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, collation: "ci_collation"),
                    change_type = table.Column<int>(type: "integer", nullable: false),
                    import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    detected_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    summary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false, collation: "ci_collation"),
                    old_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                    new_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_change", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_change_import_run_import_run_id",
                        column: x => x.import_run_id,
                        principalTable: "import_run",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_provider_change_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_change_type",
                table: "provider_change",
                column: "change_type");

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_detected_timestamp",
                table: "provider_change",
                column: "detected_timestamp");

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_import_run_id",
                table: "provider_change",
                column: "import_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_npi",
                table: "provider_change",
                column: "npi");

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_provider_id",
                table: "provider_change",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_change_sequence",
                table: "provider_change",
                column: "sequence",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderChange_Id",
                table: "provider_change",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_change");
        }
    }
}
