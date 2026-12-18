using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PCService.infrastracture.TenantMigrations
{
    /// <inheritdoc />
    public partial class AddInquiryContactDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Inquiries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Inquiries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "Inquiries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Inquiries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Address",
                table: "Inquiries");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Inquiries");

            migrationBuilder.DropColumn(
                name: "FullName",
                table: "Inquiries");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Inquiries");
        }
    }
}
