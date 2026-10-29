using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations;

[DbContext(typeof(DataContext))]
[Migration("20261029064331_AddProviderSignal")]
public partial class AddProviderSignal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "provider_signal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                license_state_count = table.Column<short>(type: "smallint", nullable: false),
                latest_out_of_state_license_issue_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                latest_out_of_state_license_state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                billing_organization_count = table.Column<short>(type: "smallint", nullable: false),
                largest_group_size = table.Column<int>(type: "integer", nullable: true),
                medicare_volume_percentile = table.Column<short>(type: "smallint", nullable: true),
                computed_from_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                computed_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_provider_signal", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_billing_organization_count",
            table: "provider_signal",
            column: "billing_organization_count");

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_largest_group_size",
            table: "provider_signal",
            column: "largest_group_size");

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_latest_out_of_state_license_issue_date",
            table: "provider_signal",
            column: "latest_out_of_state_license_issue_date");

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_license_state_count",
            table: "provider_signal",
            column: "license_state_count");

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_medicare_volume_percentile",
            table: "provider_signal",
            column: "medicare_volume_percentile");

        migrationBuilder.CreateIndex(
            name: "ix_provider_signal_provider_id",
            table: "provider_signal",
            column: "provider_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProviderSignal_Id",
            table: "provider_signal",
            column: "id");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "provider_signal");
    }
}
