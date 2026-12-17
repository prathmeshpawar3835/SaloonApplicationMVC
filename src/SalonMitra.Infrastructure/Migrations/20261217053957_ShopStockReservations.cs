using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ShopStockReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReservedUntilUtc",
                table: "ShopOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShopOrders_ReservedUntilUtc",
                table: "ShopOrders",
                column: "ReservedUntilUtc");

            migrationBuilder.CreateIndex(
                name: "IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc_Status",
                table: "ShopOrders",
                columns: new[] { "TenantId", "BranchId", "ReservedUntilUtc", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_TenantId_CreatedDate",
                table: "Appointments",
                columns: new[] { "TenantId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_TenantId_CustomerId_StartUtc",
                table: "Appointments",
                columns: new[] { "TenantId", "CustomerId", "StartUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShopOrders_ReservedUntilUtc",
                table: "ShopOrders");

            migrationBuilder.DropIndex(
                name: "IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc_Status",
                table: "ShopOrders");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_TenantId_CreatedDate",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_TenantId_CustomerId_StartUtc",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "ReservedUntilUtc",
                table: "ShopOrders");
        }
    }
}
