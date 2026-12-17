using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SalonMitra.Infrastructure.Migrations
{
    /// <summary>
    /// Downloading reports as Excel or PDF became a permission of its own. Everyone who could open reports keeps the download, so nothing
    /// changes on the day this runs. No table changes.
    /// </summary>
    public partial class ExportPermission : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO AspNetUserClaims (UserId, ClaimType, ClaimValue)
SELECT DISTINCT c.UserId, 'perm', 'export' FROM AspNetUserClaims c
WHERE c.ClaimType = 'perm' AND c.ClaimValue = 'reports'
  AND NOT EXISTS (SELECT 1 FROM AspNetUserClaims d WHERE d.UserId = c.UserId AND d.ClaimType = 'perm' AND d.ClaimValue = 'export');");
            migrationBuilder.Sql(@"
UPDATE StaffRoles SET Permissions = Permissions + ',export'
WHERE ',' + Permissions + ',' LIKE '%,reports,%' AND ',' + Permissions + ',' NOT LIKE '%,export,%';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM AspNetUserClaims WHERE ClaimType = 'perm' AND ClaimValue = 'export';");
        }
    }
}
