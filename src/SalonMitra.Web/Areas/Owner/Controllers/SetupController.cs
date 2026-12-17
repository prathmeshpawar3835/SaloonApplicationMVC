using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record SetupStep(string Title, string Help, string Controller, bool Done, string Area = "Owner");

public static class SetupSteps
{
    /// <summary>Each tick is worked out from the salon's own data, so it clears itself when the work is really done.</summary>
    public static async Task<List<SetupStep>> ComputeAsync(AppDbContext db, IMessageSender sender, int tenantId)
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId);
        return
        [
            new("Complete your salon profile", "Phone, address and GST number appear on bills and your booking page.", "Settings", salon.Phone is not null && salon.Address is not null),
            new("Set branch details", "Bookings are only offered inside opening hours.", "Branches", await db.Branches.AnyAsync(b => b.Address != null)),
            new("Add your services", "With price, time taken and GST.", "Services", await db.Services.AnyAsync()),
            new("Add your team", "Each person gets their own sign-in.", "Staff", await db.Employees.AnyAsync()),
            new("Add products and stock", "Only if you sell or use products.", "Products", await db.Products.AnyAsync()),
            new("Make it yours", "Logo and colours.", "Theme", await db.Themes.AnyAsync(t => t.TenantId == tenantId)),
            new("Take your first booking", "Book an appointment for a customer, or share your online booking link.", "Appointments", await db.Appointments.AnyAsync(), ""),
            new("Make your first bill", "Bills update stock, loyalty points and staff commission.", "Billing", await db.Invoices.AnyAsync(), ""),
            new("Connect WhatsApp or SMS", "Reminders and offers only go out once a channel is set up. Until then nothing is sent.", "Settings", sender.IsConfigured(SalonMitra.Domain.Enums.MessageChannel.WhatsApp) || sender.IsConfigured(SalonMitra.Domain.Enums.MessageChannel.Sms))
        ];
    }
}

/// <summary>The first-run checklist, also shown as a banner on the dashboard until it is complete.</summary>
public class SetupController(AppDbContext db, IMessageSender sender) : OwnerController
{
    public async Task<IActionResult> Index() => View(await SetupSteps.ComputeAsync(db, sender, TenantId));
}
