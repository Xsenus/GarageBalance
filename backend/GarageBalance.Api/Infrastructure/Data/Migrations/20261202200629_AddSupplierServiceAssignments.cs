using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarageBalance.Api.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierServiceAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "supplier_service_assignments",
                columns: table => new
                {
                    SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                    SupplierServiceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpenseTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsArchived = table.Column<bool>(type: "boolean", nullable: false),
                    ExpenseFundId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_supplier_service_assignments", x => new { x.SupplierId, x.SupplierServiceId });
                    table.ForeignKey(
                        name: "FK_supplier_service_assignments_expense_types_ExpenseTypeId",
                        column: x => x.ExpenseTypeId,
                        principalTable: "expense_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_supplier_service_assignments_funds_ExpenseFundId",
                        column: x => x.ExpenseFundId,
                        principalTable: "funds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_supplier_service_assignments_supplier_services_SupplierServ~",
                        column: x => x.SupplierServiceId,
                        principalTable: "supplier_services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_supplier_service_assignments_suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_supplier_service_assignments_ExpenseFundId",
                table: "supplier_service_assignments",
                column: "ExpenseFundId");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_service_assignments_ExpenseTypeId",
                table: "supplier_service_assignments",
                column: "ExpenseTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_service_assignments_SupplierId_ExpenseTypeId",
                table: "supplier_service_assignments",
                columns: new[] { "SupplierId", "ExpenseTypeId" },
                unique: true,
                filter: "\"IsArchived\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "IX_supplier_service_assignments_SupplierServiceId",
                table: "supplier_service_assignments",
                column: "SupplierServiceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "supplier_service_assignments");
        }
    }
}
