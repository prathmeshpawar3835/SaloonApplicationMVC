using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PublicStylistProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PublishStylistProfile",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "StylistDisplayName",
                table: "Employees",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StylistExperienceYears",
                table: "Employees",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StylistSpecializations",
                table: "Employees",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PublishStylistProfile",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "StylistDisplayName",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "StylistExperienceYears",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "StylistSpecializations",
                table: "Employees");
        }
    }
}
