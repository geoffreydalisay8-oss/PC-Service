using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PCService.infrastracture.TenantMigrations
{
    /// <inheritdoc />
    public partial class AddEquipmentLoans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ItemType",
                table: "InventoryItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Consumable");

            migrationBuilder.CreateTable(
                name: "EquipmentLoans",
                columns: table => new
                {
                    EquipmentLoanId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InventoryItemId = table.Column<int>(type: "int", nullable: false),
                    BorrowerUserId = table.Column<int>(type: "int", nullable: false),
                    PerformedByUserId = table.Column<int>(type: "int", nullable: false),
                    ServiceRequestId = table.Column<int>(type: "int", nullable: true),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CheckedOutAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Remarks = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquipmentLoans", x => x.EquipmentLoanId);
                    table.ForeignKey(
                        name: "FK_EquipmentLoans_InventoryItems_InventoryItemId",
                        column: x => x.InventoryItemId,
                        principalTable: "InventoryItems",
                        principalColumn: "InventoryItemId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentLoans_ServiceRequests_ServiceRequestId",
                        column: x => x.ServiceRequestId,
                        principalTable: "ServiceRequests",
                        principalColumn: "ServiceRequestId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentLoans_Users_BorrowerUserId",
                        column: x => x.BorrowerUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EquipmentLoans_Users_PerformedByUserId",
                        column: x => x.PerformedByUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentLoans_BorrowerUserId",
                table: "EquipmentLoans",
                column: "BorrowerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentLoans_InventoryItemId",
                table: "EquipmentLoans",
                column: "InventoryItemId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentLoans_PerformedByUserId",
                table: "EquipmentLoans",
                column: "PerformedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EquipmentLoans_ServiceRequestId",
                table: "EquipmentLoans",
                column: "ServiceRequestId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquipmentLoans");

            migrationBuilder.DropColumn(
                name: "ItemType",
                table: "InventoryItems");
        }
    }
}
