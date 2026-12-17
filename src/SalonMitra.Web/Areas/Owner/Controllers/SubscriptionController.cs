using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record Usage(string Label, long Used, int? Limit);
public record SubscriptionScreen(SubscriptionStatusInfo Status, IReadOnlyList<Usage> Usage, IReadOnlyList<SubscriptionPlan> Plans,
    IReadOnlyList<SubscriptionInvoice> Invoices, IReadOnlyList<TenantSubscription> History, SubscriptionQuote? Quote, bool CanPayOnline);

/// <summary>Stays usable after expiry, because this is where a salon renews.</summary>
[AllowWhenExpired]
public class SubscriptionController(AppDbContext db, SubscriptionService subscriptions, CommerceService commerce, Razorpay razorpay, SalonClock clock) : OwnerController
{
    public async Task<IActionResult> Index(int? planId, string? coupon)
    {
        var status = await subscriptions.GetStatusAsync(TenantId);
        ViewBag.AutoRenew = await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.AutoRenew).SingleAsync();
        var month = clock.ToUtc(new DateTime(clock.Today.Year, clock.Today.Month, 1));
        var usage = new List<Usage>
        {
            new("Branches", await db.Branches.CountAsync(b => b.IsActive), status.Current?.MaxBranches),
            new("Staff", await db.Employees.CountAsync(e => e.IsActive), status.Current?.MaxStaff),
            new("Customers", await db.Customers.CountAsync(), status.Current?.MaxCustomers),
            new("Appointments this month", await db.Appointments.CountAsync(a => a.CreatedDate >= month), status.Current?.MaxAppointments),
            new("Storage (MB)", await db.Files.Where(f => f.TenantId == TenantId).SumAsync(f => f.Size) / 1024 / 1024, status.Current?.MaxStorageMb),
        };
        SubscriptionQuote? quote = null;
        ViewBag.Problems = new List<string>();
        if (planId is int id)
        {
            try { quote = await subscriptions.QuoteAsync(TenantId, id, coupon); if (quote.Kind == SubscriptionChange.Downgrade) ViewBag.Problems = await subscriptions.FitProblemsAsync(TenantId, quote.Plan); }
            catch (BusinessException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Index)); }
        }
        return View(new SubscriptionScreen(status, usage,
            await db.Plans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.DisplayOrder).ToListAsync(),
            await db.SubscriptionInvoices.AsNoTracking().Include(i => i.Plan).Where(i => i.TenantId == TenantId).OrderByDescending(i => i.Id).Take(50).ToListAsync(),
            await db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.TenantId == TenantId).OrderByDescending(s => s.Id).Take(30).ToListAsync(),
            quote, razorpay.IsConfigured));
    }

    [HttpPost]
    public async Task<IActionResult> Order(int planId, string? coupon)
    {
        var invoice = await commerce.CreateInvoiceAsync(TenantId, planId, coupon);
        if (invoice.Total > 0 && razorpay.IsConfigured) return await Pay(invoice.Id);
        return Done(invoice.Total == 0 ? "Plan changed." : "Request recorded. It starts once the platform administrator records your payment.");
    }

    [HttpPost]
    public async Task<IActionResult> Pay(int invoiceId)
    {
        var invoice = await db.SubscriptionInvoices.AsNoTracking().SingleOrDefaultAsync(i => i.Id == invoiceId && i.TenantId == TenantId && i.Status == InvoicePaymentStatus.Pending);
        if (invoice is null) return NotFound();
        var order = await commerce.StartAsync(TenantId, PaymentPurpose.Subscription, invoice.Id, invoice.Total);
        return Redirect($"/pay/{order.ProviderOrderId}?back=%2FOwner%2FSubscription");
    }

    [HttpPost]
    public async Task<IActionResult> Cancel()
    {
        await subscriptions.CancelAsync(TenantId);
        return Done("Saved.");
    }

    [HttpPost]
    public async Task<IActionResult> AutoRenew(bool on)
    {
        (await db.Tenants.SingleAsync(t => t.Id == TenantId)).AutoRenew = on;
        db.Audit("Auto-renewal " + (on ? "on" : "off"));
        await db.SaveChangesAsync();
        return Done(on ? "A renewal invoice will be raised three days before the plan ends." : "Auto-renewal is off.");
    }

    public async Task<IActionResult> Invoice(int id)
    {
        var invoice = await db.SubscriptionInvoices.AsNoTracking().Include(i => i.Plan).SingleOrDefaultAsync(i => i.Id == id && i.TenantId == TenantId);
        if (invoice is null) return NotFound();
        ViewBag.Salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId);
        return View(invoice);
    }
}
