using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PickupHoldsAndPortalSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReservedUntilUtc",
                table: "ShopOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PortalSecurityStamp",
                table: "Customers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc",
                table: "ShopOrders",
                columns: new[] { "TenantId", "BranchId", "ReservedUntilUtc" },
                filter: "[ReservedUntilUtc] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShopOrders_TenantId_BranchId_ReservedUntilUtc",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "ReservedUntilUtc",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "PortalSecurityStamp",
                table: "Customers");
        }
    }
}
