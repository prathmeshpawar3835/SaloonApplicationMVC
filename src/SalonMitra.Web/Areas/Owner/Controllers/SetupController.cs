using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record SetupStep(string Title, string Help, string Controller, bool Done);

/// <summary>The first-run checklist. Each tick is worked out from the salon's own data.</summary>
public class SetupController(AppDbContext db) : OwnerController
{
    public async Task<IActionResult> Index()
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId);
        return View(new List<SetupStep>
        {
            new("Complete your salon profile", "Phone, address and GST number appear on bills and your booking page.", "Settings", salon.Phone is not null && salon.Address is not null),
            new("Set branch details", "Bookings are only offered inside opening hours.", "Branches", await db.Branches.AnyAsync(b => b.Address != null)),
            new("Add your services", "With price, time taken and GST.", "Services", await db.Services.AnyAsync()),
            new("Add your team", "Each person gets their own sign-in.", "Staff", await db.Employees.AnyAsync()),
            new("Add products and stock", "Only if you sell or use products.", "Products", await db.Products.AnyAsync()),
            new("Make it yours", "Logo and colours.", "Theme", await db.Themes.AnyAsync(t => t.TenantId == TenantId))
        });
    }
}
