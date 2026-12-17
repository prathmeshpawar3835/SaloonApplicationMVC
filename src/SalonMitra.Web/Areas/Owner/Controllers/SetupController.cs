using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record SetupStep(string Title, string Help, string Controller, bool Done, string Area = "Owner");
public record SetupScreen(IReadOnlyList<SetupStep> Steps, string? BookingUrl, string? BookingQr, string? StoreUrl);

/// <summary>The first-run checklist. Each tick is worked out from the salon's own data.</summary>
public class SetupController(AppDbContext db, IConfiguration config, SubscriptionService subscriptions, Razorpay payments, IMessageSender messages) : OwnerController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId, ct);
        var subscription = await subscriptions.GetStatusAsync(TenantId);
        var enabled = subscription.AllowsChanges && subscription.Has(Features.OnlineBooking);
        var publicRoot = Uri.TryCreate(config["App:PublicUrl"], UriKind.Absolute, out var root) && root.Scheme is "https" or "http"
            ? root.AbsoluteUri.TrimEnd('/') : $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
        var slug = Uri.EscapeDataString(salon.Slug);
        var booking = enabled && subscription.Has(Features.Appointments) && salon.OnlineBookingEnabled ? $"{publicRoot}/book/{slug}" : null;
        var store = enabled && subscription.Has(Features.Inventory) && salon.ShopEnabled ? $"{publicRoot}/shop/{slug}" : null;
        var steps = new List<SetupStep>
        {
            new("Complete your salon profile", "Phone, address and GST number appear on bills and your booking page.", "Settings", salon.Phone is not null && salon.Address is not null),
            new("Set branch details", "Bookings are only offered inside opening hours.", "Branches", await db.Branches.AnyAsync(b => b.IsActive && b.Address != null && b.OpensAt < b.ClosesAt, ct)),
            new("Add your services", "With price, time taken and GST.", "Services", await db.Services.AnyAsync(s => s.IsActive, ct)),
            new("Add your team", "Each person gets their own sign-in.", "Staff", await db.Employees.AnyAsync(e => e.IsActive, ct)),
            new("Add products and stock", "Only if you sell or use products.", "Products", await db.Products.AnyAsync(p => p.IsActive, ct)),
            new("Make it yours", "Logo and colours.", "Theme", await db.Themes.AnyAsync(t => t.TenantId == TenantId && t.LogoFileId != null, ct)),
            new("Review payment settings", "Choose payment methods. Online payments need a configured gateway.", "Settings", payments.IsConfigured && !payments.IsDummy),
            new("Review notification settings", "Choose the messages customers can receive.", "Marketing",
                Enum.GetValues<SalonMitra.Domain.Enums.MessageChannel>().Any(messages.IsConfigured)),
            new("Set up your storefront", "Publish the online shop once you have listed products for a branch.", "Storefront", store is not null),
            new("Import customers", "Upload your customer list from the Customers screen.", "Customers", await db.Customers.AnyAsync(ct), "")
        };
        return View(new SetupScreen(steps, booking, booking is null ? null : Barcode.Qr(booking), store));
    }
}
