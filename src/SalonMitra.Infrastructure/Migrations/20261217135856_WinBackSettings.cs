using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class WinBackSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AutoWinBack",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "WinBackDays",
                table: "Tenants",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AutoWinBack",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "WinBackDays",
                table: "Tenants");
        }
    }
}
