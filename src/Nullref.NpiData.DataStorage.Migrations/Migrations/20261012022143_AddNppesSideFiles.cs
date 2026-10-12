using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddNppesSideFiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "provider_endpoint",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                    endpoint_type_description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    endpoint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false, collation: "ci_collation"),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true, collation: "ci_collation"),
                    use_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, collation: "ci_collation"),
                    use_description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    is_affiliated = table.Column<bool>(type: "boolean", nullable: true),
                    affiliation_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_endpoint", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_endpoint_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "provider_other_name",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                    name_type = table.Column<int>(type: "integer", nullable: false),
                    created_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_other_name", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_other_name_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "provider_practice_location",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    address_line1 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                    address_line2 = table.Column<string>(type: "character varying(55)", maxLength: 55, nullable: true, collation: "ci_collation"),
                    city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                    postal_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                    postal_code5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                    country_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                    phone_extension = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_practice_location", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_practice_location_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_provider_endpoint_endpoint_type",
                table: "provider_endpoint",
                column: "endpoint_type");

            migrationBuilder.CreateIndex(
                name: "ix_provider_endpoint_provider_id",
                table: "provider_endpoint",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderEndpoint_Id",
                table: "provider_endpoint",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_other_name_provider_id",
                table: "provider_other_name",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderOtherName_Id",
                table: "provider_other_name",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_practice_location_postal_code5",
                table: "provider_practice_location",
                column: "postal_code5");

            migrationBuilder.CreateIndex(
                name: "ix_provider_practice_location_provider_id",
                table: "provider_practice_location",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_practice_location_state_city",
                table: "provider_practice_location",
                columns: new[] { "state", "city" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderPracticeLocation_Id",
                table: "provider_practice_location",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "provider_endpoint");

            migrationBuilder.DropTable(
                name: "provider_other_name");

            migrationBuilder.DropTable(
                name: "provider_practice_location");
        }
    }
}
