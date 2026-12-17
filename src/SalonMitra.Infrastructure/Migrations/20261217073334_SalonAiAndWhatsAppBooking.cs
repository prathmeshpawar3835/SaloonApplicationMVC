using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SalonAiAndWhatsAppBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AiWhatsAppOptIn",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "AiUsages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: true),
                    DayUtc = table.Column<DateOnly>(type: "date", nullable: false),
                    IsImage = table.Column<bool>(type: "bit", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AiWhatsAppMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    MessageKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ProtectedPayload = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiWhatsAppMessages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiUsages_DayUtc_IsImage_TenantId_CustomerId",
                table: "AiUsages",
                columns: new[] { "DayUtc", "IsImage", "TenantId", "CustomerId" });

            migrationBuilder.CreateIndex(
                name: "IX_AiWhatsAppMessages_ExpiresUtc",
                table: "AiWhatsAppMessages",
                column: "ExpiresUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AiWhatsAppMessages_MessageKey",
                table: "AiWhatsAppMessages",
                column: "MessageKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiUsages");

            migrationBuilder.DropTable(
                name: "AiWhatsAppMessages");

            migrationBuilder.DropColumn(
                name: "AiWhatsAppOptIn",
                table: "Customers");
        }
    }
}
