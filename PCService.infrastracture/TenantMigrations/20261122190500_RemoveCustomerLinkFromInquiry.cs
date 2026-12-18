using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PCService.infrastracture.data;

#nullable disable

namespace PCService.infrastracture.TenantMigrations
{
    [DbContext(typeof(TenantCrmDbContext))]
    [Migration("20261122190500_RemoveCustomerLinkFromInquiry")]
    public partial class RemoveCustomerLinkFromInquiry : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "Inquiries");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "Inquiries",
                type: "int",
                nullable: true);
        }
    }
}
