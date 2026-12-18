using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PCService.infrastracture.data;

#nullable disable

namespace PCService.infrastracture.TenantMigrations
{
    [DbContext(typeof(TenantCrmDbContext))]
    [Migration("20261122191000_RemoveFeedbackServiceRequestLink")]
    public partial class RemoveFeedbackServiceRequestLink : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FeedbackComplaints_ServiceRequests_RepairRequestId",
                table: "FeedbackComplaints");

            migrationBuilder.DropIndex(
                name: "IX_FeedbackComplaints_RepairRequestId",
                table: "FeedbackComplaints");

            migrationBuilder.DropColumn(
                name: "RepairRequestId",
                table: "FeedbackComplaints");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RepairRequestId",
                table: "FeedbackComplaints",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeedbackComplaints_RepairRequestId",
                table: "FeedbackComplaints",
                column: "RepairRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_FeedbackComplaints_ServiceRequests_RepairRequestId",
                table: "FeedbackComplaints",
                column: "RepairRequestId",
                principalTable: "ServiceRequests",
                principalColumn: "ServiceRequestId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
