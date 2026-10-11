using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nullref.NpiData.DataStorage.Migrations.Migrations
{
    /// <inheritdoc />
    public partial class AddMedicarePendingRevalidationAndSuppliers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "medical_equipment_supplier",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_id = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false, collation: "ci_collation"),
                    business_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                    practice_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    address_line1 = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "ci_collation"),
                    city = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true, collation: "ci_collation"),
                    state = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true, collation: "ci_collation"),
                    zip5 = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true, collation: "ci_collation"),
                    phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true, collation: "ci_collation"),
                    accepts_assignment = table.Column<bool>(type: "boolean", nullable: true),
                    participation_begin_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    specialties = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true, collation: "ci_collation"),
                    latitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                    longitude = table.Column<double>(type: "numeric(18,4)", nullable: true),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_medical_equipment_supplier", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "provider_medicare_pending",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_medicare_pending", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_medicare_pending_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "provider_revalidation_due",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<Guid>(type: "uuid", nullable: false),
                    enrollment_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "ci_collation"),
                    due_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_provider_revalidation_due", x => x.id);
                    table.ForeignKey(
                        name: "fk_provider_revalidation_due_provider_provider_id",
                        column: x => x.provider_id,
                        principalTable: "provider",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "medical_equipment_supplier_category",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "ci_collation"),
                    created_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    created_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    modified_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true, collation: "ci_collation"),
                    modified_timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_medical_equipment_supplier_category", x => x.id);
                    table.ForeignKey(
                        name: "fk_medical_equipment_supplier_category_medical_equipment_suppl",
                        column: x => x.supplier_id,
                        principalTable: "medical_equipment_supplier",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_medical_equipment_supplier_state",
                table: "medical_equipment_supplier",
                column: "state");

            migrationBuilder.CreateIndex(
                name: "ix_medical_equipment_supplier_supplier_id",
                table: "medical_equipment_supplier",
                column: "supplier_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_medical_equipment_supplier_zip5",
                table: "medical_equipment_supplier",
                column: "zip5");

            migrationBuilder.CreateIndex(
                name: "IX_MedicalEquipmentSupplier_Id",
                table: "medical_equipment_supplier",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_medical_equipment_supplier_category_supplier_id_category",
                table: "medical_equipment_supplier_category",
                columns: new[] { "supplier_id", "category" });

            migrationBuilder.CreateIndex(
                name: "IX_MedicalEquipmentSupplierCategory_Id",
                table: "medical_equipment_supplier_category",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_medicare_pending_provider_id_category",
                table: "provider_medicare_pending",
                columns: new[] { "provider_id", "category" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderMedicarePending_Id",
                table: "provider_medicare_pending",
                column: "id");

            migrationBuilder.CreateIndex(
                name: "ix_provider_revalidation_due_due_date",
                table: "provider_revalidation_due",
                column: "due_date");

            migrationBuilder.CreateIndex(
                name: "ix_provider_revalidation_due_provider_id_enrollment_id",
                table: "provider_revalidation_due",
                columns: new[] { "provider_id", "enrollment_id" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderRevalidationDue_Id",
                table: "provider_revalidation_due",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "medical_equipment_supplier_category");

            migrationBuilder.DropTable(
                name: "provider_medicare_pending");

            migrationBuilder.DropTable(
                name: "provider_revalidation_due");

            migrationBuilder.DropTable(
                name: "medical_equipment_supplier");
        }
    }
}
