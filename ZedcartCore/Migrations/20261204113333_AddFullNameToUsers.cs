using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZedcartCore.Migrations
{
    public partial class AddFullNameToUsers : Migration
    {
        // Add FullName Column
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "AspNetUsers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        // Remove FullName Column During Rollback
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FullName",
                table: "AspNetUsers");
        }
    }
}