using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.SuperAdmin.Controllers;

public record RevenueScreen(IReadOnlyList<SubscriptionInvoice> Invoices, IReadOnlyDictionary<int, string> Salons, IReadOnlyList<SubscriptionCoupon> Coupons);

public record Recon(PaymentOrder Order, string Issue, bool CanFix);
public record ReconScreen(IReadOnlyList<Recon> Rows, int Paid, int Failed, int Open, decimal PaidTotal);

public class RevenueController(AppDbContext db, CommerceService commerce, SalonClock clock) : SuperAdminController
{
    public async Task<IActionResult> Index() => View(new RevenueScreen(
        await db.SubscriptionInvoices.AsNoTracking().Include(i => i.Plan).OrderBy(i => i.Status != InvoicePaymentStatus.Pending).ThenByDescending(i => i.Id).Take(300).ToListAsync(),
        await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name),
        await db.SubscriptionCoupons.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync()));

    private IActionResult Done(string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Compares what the gateway says with what the platform recorded.</summary>
    public async Task<IActionResult> Reconcile()
    {
        var orders = await db.PaymentOrders.IgnoreQueryFilters().AsNoTracking().OrderByDescending(o => o.Id).Take(300).ToListAsync();
        var paidSub = orders.Where(o => o.Purpose == PaymentPurpose.Subscription && o.Status == GatewayStatus.Paid).Select(o => o.ReferenceId).ToList();
        var notActive = await db.SubscriptionInvoices.IgnoreQueryFilters().Where(i => paidSub.Contains(i.Id) && i.Status != InvoicePaymentStatus.Paid).Select(i => i.Id).ToListAsync();
        var paidBills = orders.Where(o => o.Purpose == PaymentPurpose.Invoice && o.Status == GatewayStatus.Paid && o.ProviderPaymentId != null).Select(o => o.ProviderPaymentId!).ToList();
        var recorded = await db.Payments.IgnoreQueryFilters().Where(p => paidBills.Contains(p.Reference!)).Select(p => p.Reference!).ToListAsync();
        var dayAgo = clock.UtcNow.AddDays(-1);
        var rows = new List<Recon>();
        foreach (var o in orders)
        {
            if (o.Status == GatewayStatus.Paid && o.Purpose == PaymentPurpose.Subscription && notActive.Contains(o.ReferenceId)) rows.Add(new(o, "Paid at the gateway but the plan was not activated", true));
            else if (o.Status == GatewayStatus.Paid && o.Purpose == PaymentPurpose.Invoice && o.ProviderPaymentId != null && !recorded.Contains(o.ProviderPaymentId)) rows.Add(new(o, "Paid at the gateway but not recorded on the bill", false));
            else if (o.Status == GatewayStatus.Failed) rows.Add(new(o, "Payment failed", false));
            else if (o.Status == GatewayStatus.Created && o.CreatedDate < dayAgo) rows.Add(new(o, "Waiting for over a day; probably abandoned", false));
        }
        return View(new ReconScreen(rows, orders.Count(o => o.Status == GatewayStatus.Paid), orders.Count(o => o.Status == GatewayStatus.Failed),
            orders.Count(o => o.Status == GatewayStatus.Created), orders.Where(o => o.Status == GatewayStatus.Paid).Sum(o => o.Amount)));
    }

    [HttpPost]
    public async Task<IActionResult> ReApply(int orderId)
    {
        var order = await db.PaymentOrders.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(o => o.Id == orderId && o.Purpose == PaymentPurpose.Subscription && o.Status == GatewayStatus.Paid);
        if (order is null) return NotFound();
        await commerce.MarkPaidAsync(order.ReferenceId, "Reconciled", order.ProviderPaymentId);
        TempData["Success"] = "The plan is now active.";
        return RedirectToAction(nameof(Reconcile));
    }

    [HttpPost]
    public async Task<IActionResult> MarkPaid(int id, string? reference)
    {
        await commerce.MarkPaidAsync(id, User.Identity!.Name!, reference);
        return Done("Payment recorded and the plan is active.");
    }

    [HttpPost]
    public async Task<IActionResult> CancelInvoice(int id)
    {
        await db.SubscriptionInvoices.Where(i => i.Id == id && i.Status == InvoicePaymentStatus.Pending)
            .ExecuteUpdateAsync(u => u.SetProperty(i => i.Status, InvoicePaymentStatus.Cancelled));
        return Done("Request cancelled.");
    }

    [HttpPost]
    public async Task<IActionResult> AddCoupon(string code, decimal percent, decimal amount, DateOnly validFrom, DateOnly validTo, int? maxUses)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 30 || percent is < 0 or > 100 || amount < 0 || percent + amount == 0 || validTo < validFrom || validTo < clock.Today)
            throw new BusinessException("Enter a code, a discount and a valid date range.");
        db.SubscriptionCoupons.Add(new SubscriptionCoupon { Code = code, Percent = percent, Amount = amount, ValidFrom = validFrom, ValidTo = validTo, MaxUses = maxUses });
        db.Audit("Plan coupon added", code);
        await db.SaveChangesAsync();
        return Done("Coupon added.");
    }

    [HttpPost]
    public async Task<IActionResult> ToggleCoupon(int id)
    {
        var coupon = await db.SubscriptionCoupons.FindAsync(id);
        if (coupon is null) return NotFound();
        coupon.IsActive = !coupon.IsActive;
        await db.SaveChangesAsync();
        return Done("Coupon updated.");
    }
}

public record ConfigField(string Key, bool Secret, bool IsSet, string? Value);

public class ConfigController(AppDbContext db, DbSettingsSource settings, IDataProtectionProvider protection, IConfiguration config) : SuperAdminController
{
    public IActionResult Index() => View(DbSettingsSource.Keys.Select(k =>
        // A stored secret is never sent back to the browser.
        new ConfigField(k, DbSettingsSource.IsSecret(k), !string.IsNullOrEmpty(config[k]), DbSettingsSource.IsSecret(k) ? null : config[k])).ToList());

    [HttpPost]
    public async Task<IActionResult> Save(Dictionary<string, string?> values, List<string> clear)
    {
        foreach (var key in DbSettingsSource.Keys)
        {
            var value = values.GetValueOrDefault(key);
            // An empty secret box means "leave it as it is"; ticking clear removes it.
            if (DbSettingsSource.IsSecret(key) && string.IsNullOrWhiteSpace(value) && !clear.Contains(key)) continue;
            await settings.SaveAsync(db, protection, key, clear.Contains(key) ? null : value);
        }
        db.Audit("Platform settings changed");
        await db.SaveChangesAsync();
        await settings.LoadAsync(db, protection);
        TempData["Success"] = "Settings saved.";
        return RedirectToAction(nameof(Index));
    }
}

public record SalonDetails(Tenant Salon, IReadOnlyList<TenantSubscription> History, IReadOnlyList<SubscriptionInvoice> Invoices,
    IReadOnlyList<string> Branches, string? OwnerEmail, int Staff, int Customers, int Appointments, IReadOnlyList<AuditLog>? Activity);

public class SupportAccessController(AppDbContext db, SalonClock clock) : SuperAdminController
{
    /// <summary>Counts and history only. Activity is shown only while the owner has allowed support access, and each view is logged.</summary>
    public async Task<IActionResult> Index(int id)
    {
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id);
        if (salon is null) return NotFound();
        var allowed = salon.SupportAccessUntilUtc > clock.UtcNow;
        var owner = await db.Users.Where(u => u.TenantId == id && db.UserRoles.Any(r => r.UserId == u.Id && db.Roles.Any(x => x.Id == r.RoleId && x.Name == SalonMitra.Infrastructure.Identity.Roles.Owner)))
            .Select(u => u.Email).FirstOrDefaultAsync();
        if (allowed)
        {
            db.Audit("Support access used", User.Identity!.Name, id);
            await db.SaveChangesAsync();
        }
        return View(new SalonDetails(salon,
            await db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.TenantId == id).OrderByDescending(s => s.Id).ToListAsync(),
            await db.SubscriptionInvoices.AsNoTracking().Include(i => i.Plan).Where(i => i.TenantId == id).OrderByDescending(i => i.Id).Take(30).ToListAsync(),
            await db.Branches.IgnoreQueryFilters().Where(b => b.TenantId == id).Select(b => b.Name).ToListAsync(), owner,
            await db.Employees.IgnoreQueryFilters().CountAsync(e => e.TenantId == id && e.IsActive),
            await db.Customers.IgnoreQueryFilters().CountAsync(c => c.TenantId == id),
            await db.Appointments.IgnoreQueryFilters().CountAsync(a => a.TenantId == id),
            allowed ? await db.AuditLogs.AsNoTracking().Where(a => a.TenantId == id).OrderByDescending(a => a.Id).Take(100).ToListAsync() : null));
    }

    [HttpPost]
    public async Task<IActionResult> Update(int id, string name, string? gstNumber, string? phone, string? email, string? address)
    {
        var salon = await db.Tenants.FindAsync(id);
        if (salon is null) return NotFound();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new BusinessException("Enter the salon name.");
        (salon.Name, salon.GstNumber, salon.Phone, salon.Email, salon.Address) = (name.Trim(), gstNumber, phone, email, address);
        db.Audit("Salon details changed", salon.Name, id);
        await db.SaveChangesAsync();
        TempData["Success"] = "Salon saved.";
        return RedirectToAction(nameof(Index), new { id });
    }
}
