using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <summary>
    /// Manual discounts and refunds became permissions of their own. Everyone who could bill keeps being able to give a discount,
    /// so nothing changes on the day this runs; refunds stay with owners until an owner grants them. No table changes.
    /// </summary>
    public partial class DiscountRefundPermissions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO AspNetUserClaims (UserId, ClaimType, ClaimValue)
SELECT DISTINCT c.UserId, 'perm', 'discount' FROM AspNetUserClaims c
WHERE c.ClaimType = 'perm' AND c.ClaimValue = 'billing'
  AND NOT EXISTS (SELECT 1 FROM AspNetUserClaims d WHERE d.UserId = c.UserId AND d.ClaimType = 'perm' AND d.ClaimValue = 'discount');");
            migrationBuilder.Sql(@"
UPDATE StaffRoles SET Permissions = Permissions + ',discount'
WHERE ',' + Permissions + ',' LIKE '%,billing,%' AND ',' + Permissions + ',' NOT LIKE '%,discount,%';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM AspNetUserClaims WHERE ClaimType = 'perm' AND ClaimValue IN ('discount', 'refund');");
        }
    }
}
