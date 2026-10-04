using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261004011355_AddProviderIndustryPayment")]
public partial class AddProviderIndustryPayment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "provider_industry_payment",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                category = table.Column<int>(type: "integer", nullable: false),
                program_year = table.Column<int>(type: "integer", nullable: false),
                total_dollars = table.Column<long>(type: "bigint", nullable: false),
                payment_count = table.Column<int>(type: "integer", nullable: false),
                top_nature_of_payment = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_industry_payment", x => x.id);
                table.ForeignKey(
                    name: "fk_provider_industry_payment_provider_provider_id",
                    column: x => x.provider_id,
                    principalTable: "provider",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_industry_payment_provider_id_category",
            table: "provider_industry_payment",
            columns: new[] { "provider_id", "category" });

        migrationBuilder.CreateIndex(
            name: "IX_ProviderIndustryPayment_Id",
            table: "provider_industry_payment",
            column: "id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "provider_industry_payment");
    }
}
