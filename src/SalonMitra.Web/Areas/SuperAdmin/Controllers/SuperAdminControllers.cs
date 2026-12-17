using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.SuperAdmin.Controllers;

[Area("SuperAdmin"), Authorize(Roles = Roles.SuperAdmin)]
public abstract class SuperAdminController : Controller;

public record SalonRow(Tenant Tenant, TenantSubscription? Subscription, SubscriptionState State);
public record PlatformDashboard(int Total, int Active, int Suspended, int Trial, int Expired, int RenewingSoon,
    decimal Revenue, decimal MonthlyRecurring, IReadOnlyList<SalonRow> Recent)
{
    public int Inactive { get; init; }
    public decimal Outstanding { get; init; }
    public int NewThisMonth { get; init; }
    public int OpenTickets { get; init; }
    public decimal ChurnPercent { get; init; }
    public IReadOnlyList<SalonRow> Renewals { get; init; } = [];
    public IReadOnlyList<AuditLog> Activity { get; init; } = [];
    public ChartData RevenueChart { get; init; } = null!;
    public ChartData GrowthChart { get; init; } = null!;
}

public static class SalonQueries
{
    /// <summary>Platform figures only: no salon customer or staff data is read here.</summary>
    public static async Task<List<SalonRow>> RowsAsync(AppDbContext db, DateOnly today)
    {
        var tenants = await db.Tenants.AsNoTracking().OrderByDescending(t => t.Id).ToListAsync();
        var subscriptions = await db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.StartsOn <= today).ToListAsync();
        var current = subscriptions.GroupBy(s => s.TenantId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id).First());
        return tenants.Select(t =>
        {
            var s = current.GetValueOrDefault(t.Id);
            return new SalonRow(t, s, SubscriptionRules.State(s?.StartsOn, s?.EndsOn, s?.GraceDays ?? 0, today));
        }).ToList();
    }
}

public class DashboardController(AppDbContext db, SalonClock clock) : SuperAdminController
{
    public async Task<IActionResult> Index()
    {
        var today = clock.Today;
        var rows = await SalonQueries.RowsAsync(db, today);
        var paid = await db.Subscriptions.AsNoTracking().Where(s => !s.IsTrial).Select(s => s.Amount).ToListAsync();
        var monthly = rows.Where(r => r.State == SubscriptionState.Active && r.Subscription is { IsTrial: false, EndsOn: not null })
            .Sum(r => BillingCalculator.Round(r.Subscription!.Amount * 30m / (r.Subscription.EndsOn!.Value.DayNumber - r.Subscription.StartsOn.DayNumber + 1)));
        var months = Enumerable.Range(0, 12).Select(i => new DateOnly(today.Year, today.Month, 1).AddMonths(i - 11)).ToList();
        var since = clock.ToUtc(months[0].ToDateTime(TimeOnly.MinValue));
        var invoices = await db.SubscriptionInvoices.AsNoTracking().Where(i => i.Status == InvoicePaymentStatus.Paid && i.PaidUtc >= since).Select(i => new { i.PaidUtc, i.Total }).ToListAsync();
        // Churn: of the salons whose term ended in the last 30 days, the share that did not buy another.
        var lapsed = rows.Count(r => r.State == SubscriptionState.Expired && r.Subscription?.EndsOn >= today.AddDays(-30));
        var paying = rows.Count(r => r.Subscription is { IsTrial: false } && r.State is SubscriptionState.Active or SubscriptionState.Grace);
        var model = new PlatformDashboard(rows.Count,
            rows.Count(r => r.Tenant.Status == TenantStatus.Active),
            rows.Count(r => r.Tenant.Status == TenantStatus.Suspended),
            rows.Count(r => r.Subscription?.IsTrial == true && r.State == SubscriptionState.Active),
            rows.Count(r => r.State == SubscriptionState.Expired),
            rows.Count(r => r.Subscription?.EndsOn is DateOnly e && e >= today && e <= today.AddDays(7)),
            paid.Sum(), monthly, rows.Take(8).ToList())
        {
            Inactive = rows.Count(r => r.Tenant.Status == TenantStatus.Inactive),
            Outstanding = await db.SubscriptionInvoices.Where(i => i.Status == InvoicePaymentStatus.Pending).SumAsync(i => i.Total),
            NewThisMonth = rows.Count(r => clock.ToLocal(r.Tenant.CreatedDate) >= months[^1].ToDateTime(TimeOnly.MinValue)),
            OpenTickets = await db.Tickets.IgnoreQueryFilters().CountAsync(t => t.Status == TicketStatus.Open || t.Status == TicketStatus.InProgress),
            ChurnPercent = paying + lapsed == 0 ? 0 : Math.Round(lapsed * 100m / (paying + lapsed), 1),
            Renewals = rows.Where(r => r.Subscription?.EndsOn is DateOnly e && e >= today && e <= today.AddDays(30)).OrderBy(r => r.Subscription!.EndsOn).Take(10).ToList(),
            Activity = await db.AuditLogs.AsNoTracking().Where(a => a.Action.StartsWith("Salon") || a.Action.StartsWith("Subscription") || a.Action.StartsWith("Plan")).OrderByDescending(a => a.Id).Take(10).ToListAsync(),
            RevenueChart = new("bar", "Subscription payments by month", months.Select(m => m.ToString("MMM")).ToList(),
                months.Select(m => invoices.Where(i => clock.ToLocal(i.PaidUtc!.Value) is var d && d.Year == m.Year && d.Month == m.Month).Sum(i => i.Total)).ToList()),
            GrowthChart = new("line", "Salons on the platform by month", months.Select(m => m.ToString("MMM")).ToList(),
                months.Select(m => (decimal)rows.Count(r => clock.ToLocal(r.Tenant.CreatedDate) < m.AddMonths(1).ToDateTime(TimeOnly.MinValue))).ToList())
        };
        return View(model);
    }
}

public class PlanInput
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, StringLength(30), RegularExpression("^[A-Za-z0-9_-]+$")] public string Code { get; set; } = "";
    [StringLength(300)] public string? Description { get; set; }
    [Range(0, 10_000_000)] public decimal Price { get; set; }
    [Range(0, 100), Display(Name = "Tax %")] public decimal TaxPercent { get; set; } = 18;
    public BillingCycle Cycle { get; set; }
    [Range(1, 36500), Display(Name = "Days (custom cycle)")] public int? ValidityDays { get; set; } = 30;
    [Range(1, 10_000_000), Display(Name = "Appointments a month (blank = unlimited)")] public int? MaxAppointments { get; set; }
    [Range(1, 1_000_000), Display(Name = "Storage MB (blank = unlimited)")] public int? MaxStorageMb { get; set; }
    [Range(0, 365), Display(Name = "Trial days")] public int TrialDays { get; set; }
    [Range(0, 90), Display(Name = "Grace days")] public int GraceDays { get; set; }
    [Range(1, 100000), Display(Name = "Max branches (blank = unlimited)")] public int? MaxBranches { get; set; }
    [Range(1, 100000), Display(Name = "Max staff (blank = unlimited)")] public int? MaxStaff { get; set; }
    [Range(1, 10_000_000), Display(Name = "Max customers (blank = unlimited)")] public int? MaxCustomers { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsRecommended { get; set; }
    [Display(Name = "Display order")] public int DisplayOrder { get; set; }
    public List<string> Features { get; set; } = [];
}

public class PlansController(AppDbContext db) : SuperAdminController
{
    public async Task<IActionResult> Index() => View(await db.Plans.AsNoTracking().OrderBy(p => p.DisplayOrder).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        if (id == 0) return View(new PlanInput { Features = Features.All.Where(feature => feature != Features.Ai).ToList() });
        var p = await db.Plans.FindAsync(id);
        if (p is null) return NotFound();
        return View(new PlanInput
        {
            Id = p.Id, Name = p.Name, Code = p.Code, Description = p.Description, Price = p.Price, TaxPercent = p.TaxPercent,
            ValidityDays = p.ValidityDays, TrialDays = p.TrialDays, GraceDays = p.GraceDays, MaxBranches = p.MaxBranches,
            MaxStaff = p.MaxStaff, MaxCustomers = p.MaxCustomers, Cycle = p.Cycle, MaxAppointments = p.MaxAppointments, MaxStorageMb = p.MaxStorageMb, IsActive = p.IsActive, IsRecommended = p.IsRecommended,
            DisplayOrder = p.DisplayOrder, Features = [.. p.Features.Split(',', StringSplitOptions.RemoveEmptyEntries)]
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(PlanInput input)
    {
        var code = input.Code.Trim().ToUpperInvariant();
        if (await db.Plans.AnyAsync(p => p.Code == code && p.Id != input.Id)) ModelState.AddModelError(nameof(input.Code), "That code is in use.");
        if (!ModelState.IsValid) return View(input);
        var plan = input.Id == 0 ? new SubscriptionPlan() : await db.Plans.FindAsync(input.Id);
        if (plan is null) return NotFound();
        (plan.Name, plan.Code, plan.Description, plan.Price, plan.TaxPercent) = (input.Name.Trim(), code, input.Description, input.Price, input.TaxPercent);
        (plan.ValidityDays, plan.TrialDays, plan.GraceDays, plan.IsActive, plan.IsRecommended) = (input.ValidityDays, input.TrialDays, input.GraceDays, input.IsActive, input.IsRecommended);
        (plan.MaxBranches, plan.MaxStaff, plan.MaxCustomers, plan.DisplayOrder) = (input.MaxBranches, input.MaxStaff, input.MaxCustomers, input.DisplayOrder);
        (plan.Cycle, plan.MaxAppointments, plan.MaxStorageMb) = (input.Cycle, input.MaxAppointments, input.MaxStorageMb);
        plan.ValidityDays = input.Cycle switch
        {
            BillingCycle.Monthly => 30, BillingCycle.Quarterly => 91, BillingCycle.HalfYearly => 182, BillingCycle.Yearly => 365,
            BillingCycle.Lifetime => null, _ => input.ValidityDays ?? 30
        };
        plan.Features = string.Join(',', input.Features.Intersect(Features.All));
        if (input.Id == 0) db.Plans.Add(plan);
        db.Audit("Plan saved", plan.Code);
        await db.SaveChangesAsync();
        TempData["Success"] = "Plan saved. Existing subscriptions keep the terms they were sold.";
        return RedirectToAction(nameof(Index));
    }
}

public class SalonInput
{
    [Required, StringLength(100), Display(Name = "Salon name")] public string Name { get; set; } = "";
    [Required, StringLength(50), Display(Name = "Web address")] public string Slug { get; set; } = "";
    [Required, StringLength(80), Display(Name = "Owner name")] public string OwnerName { get; set; } = "";
    [Required, EmailAddress, Display(Name = "Owner email")] public string OwnerEmail { get; set; } = "";
    [Required, DataType(DataType.Password), Display(Name = "Temporary password")] public string OwnerPassword { get; set; } = "";
    [Required, StringLength(80), Display(Name = "First branch")] public string BranchName { get; set; } = "";
    [Range(1, int.MaxValue, ErrorMessage = "Choose a plan."), Display(Name = "Plan")] public int PlanId { get; set; }
    [Display(Name = "Start with the free trial")] public bool Trial { get; set; }
}

public class SalonsController(AppDbContext db, SalonClock clock, OnboardingService onboarding, SubscriptionService subscriptions) : SuperAdminController
{
    private async Task LoadPlansAsync() =>
        ViewBag.Plans = await db.Plans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.DisplayOrder).ToListAsync();

    public async Task<IActionResult> Index()
    {
        await LoadPlansAsync();
        return View(await SalonQueries.RowsAsync(db, clock.Today));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadPlansAsync();
        return View(new SalonInput());
    }

    [HttpPost]
    public async Task<IActionResult> Create(SalonInput i)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await onboarding.RegisterAsync(new NewSalon(i.Name, i.Slug, i.OwnerName, i.OwnerEmail, i.OwnerPassword, i.BranchName, i.PlanId, i.Trial));
                TempData["Success"] = "Salon registered. Give the owner their temporary password and ask them to change it.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) { ModelState.AddModelError("", ex.Message); }
        }
        await LoadPlansAsync();
        return View(i);
    }

    [HttpPost]
    public async Task<IActionResult> Assign(int tenantId, int planId)
    {
        if (!await db.Tenants.AnyAsync(t => t.Id == tenantId)) return NotFound();
        var s = await subscriptions.AssignAsync(tenantId, planId, trial: false);
        TempData["Success"] = $"Subscription recorded from {s.StartsOn.ToString(Prefs.Date)}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Status(int tenantId, TenantStatus status)
    {
        var tenant = await db.Tenants.FindAsync(tenantId);
        if (tenant is null || !Enum.IsDefined(status)) return NotFound();
        tenant.Status = status;
        db.Audit("Salon status changed", $"{tenant.Name}: {status}", tenant.Id);
        await db.SaveChangesAsync();
        TempData["Success"] = $"{tenant.Name} is now {status}.";
        return RedirectToAction(nameof(Index));
    }
}
