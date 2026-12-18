using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PCService.infrastracture.data;

#nullable disable

namespace PCService.infrastracture.TenantMigrations
{
    [DbContext(typeof(TenantCrmDbContext))]
    [Migration("20261121203000_LinkFeedbackToInquiry")]
    public partial class LinkFeedbackToInquiry : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "FeedbackComplaints",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "InquiryId",
                table: "FeedbackComplaints",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FeedbackComplaints_InquiryId",
                table: "FeedbackComplaints",
                column: "InquiryId");

            migrationBuilder.AddForeignKey(
                name: "FK_FeedbackComplaints_Inquiries_InquiryId",
                table: "FeedbackComplaints",
                column: "InquiryId",
                principalTable: "Inquiries",
                principalColumn: "InquiryId",
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FeedbackComplaints_Inquiries_InquiryId",
                table: "FeedbackComplaints");

            migrationBuilder.DropIndex(
                name: "IX_FeedbackComplaints_InquiryId",
                table: "FeedbackComplaints");

            migrationBuilder.DropColumn(
                name: "InquiryId",
                table: "FeedbackComplaints");

            migrationBuilder.Sql(
                "UPDATE FeedbackComplaints SET CustomerId = 0 WHERE CustomerId IS NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "CustomerId",
                table: "FeedbackComplaints",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
