using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

/// <summary>Screens in the salon area. Each one says who may open it: owners only, or staff with a permission.</summary>
[Area("Owner")]
public abstract class SalonController : Controller
{
    protected int TenantId => int.Parse(User.FindFirstValue(ClaimNames.TenantId)!);
    protected IActionResult Done(string message, string action = "Index")
    {
        TempData["Success"] = message;
        return RedirectToAction(action);
    }
}

[Authorize(Roles = Roles.Owner)]
public abstract class OwnerController : SalonController;

public record Figure(string Label, decimal Value);
public record OwnerDashboard(DateOnly From, DateOnly To, int? BranchId, IReadOnlyList<Branch> Branches,
    decimal Revenue, decimal Outstanding, int Invoices, int Appointments, int Completed, int Pending, int NewCustomers, int ActiveStaff,
    IReadOnlyList<Figure> ByMode, IReadOnlyList<Figure> Trend, IReadOnlyList<Figure> TopServices,
    IReadOnlyList<Figure> TopStaff, IReadOnlyList<Figure> ByBranch, IReadOnlyList<string> LowStock)
{
    public decimal Today { get; init; }
    public decimal Month { get; init; }
    public decimal Year { get; init; }
    public int Upcoming { get; init; }
    public int WalkInBills { get; init; }
    public int WalkInAppointments { get; init; }
    public int Returning { get; init; }
    public int VisitingCustomers { get; init; }
    public int PresentToday { get; init; }
    public decimal Expenses { get; init; }
    public decimal GrossProfit { get; init; }
    public decimal NetProfit { get; init; }
    public IReadOnlyList<string> Birthdays { get; init; } = [];
    public IReadOnlyList<string> MembershipsEnding { get; init; } = [];
    public IReadOnlyList<Figure> TopProducts { get; init; } = [];
    public SubscriptionStatusInfo? Subscription { get; init; }
}

public class DashboardController(AppDbContext db, SalonClock clock, ReportService reports, SubscriptionService subscriptions) : OwnerController
{
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, int? branchId, CancellationToken ct)
    {
        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync(ct);
        if (branchId is int selected && !branches.Any(b => b.Id == selected)) return NotFound();
        var end = to ?? clock.Today;
        var start = from ?? end;
        if (start > end) (start, end) = (end, start);
        var fromUtc = clock.ToUtc(start.ToDateTime(TimeOnly.MinValue));
        var toUtc = clock.ToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue));

        var invoices = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && (branchId == null || i.BranchId == branchId));
        var period = invoices.Where(i => i.CreatedDate >= fromUtc && i.CreatedDate < toUtc);
        var lines = db.InvoiceLines.AsNoTracking().Where(l => period.Any(i => i.Id == l.InvoiceId));
        var appointments = db.Appointments.AsNoTracking().Where(a => a.StartUtc >= fromUtc && a.StartUtc < toUtc && (branchId == null || a.BranchId == branchId));

        var sales = await period.GroupBy(i => i.BranchId)
            .Select(group => new { BranchId = group.Key, Total = group.Sum(i => i.Total - i.Credited), Paid = group.Sum(i => i.Paid), Count = group.Count() })
            .ToListAsync(ct);
        var statuses = await appointments.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var modes = await db.Payments.AsNoTracking().Where(p => period.Any(i => i.Id == p.InvoiceId))
            .GroupBy(p => p.Mode).Select(g => new { g.Key, Sum = g.Sum(p => p.Amount) }).ToListAsync();
        var services = await lines.Where(l => l.Kind == ItemKind.Service).GroupBy(l => l.Description)
            .Select(g => new { g.Key, Sum = g.Sum(l => l.Total - l.CreditedTaxable - l.CreditedTax) }).OrderByDescending(x => x.Sum).Take(5).ToListAsync();
        var products = await lines.Where(l => l.Kind == ItemKind.Product).GroupBy(l => l.Description)
            .Select(g => new { g.Key, Sum = g.Sum(l => l.Total - l.CreditedTaxable - l.CreditedTax) })
            .OrderByDescending(x => x.Sum).ThenBy(x => x.Key).Take(5).ToListAsync(ct);
        var staff = await lines.Where(l => l.EmployeeId != null).GroupBy(l => l.EmployeeId)
            .Select(g => new { g.Key, Sum = g.Sum(l => l.Total - l.CreditedTaxable - l.CreditedTax) }).OrderByDescending(x => x.Sum).Take(5).ToListAsync();
        var names = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.FullName);
        var branchNames = branches.ToDictionary(b => b.Id, b => b.Name);

        var today = clock.Today;
        ViewBag.Announcements = await db.Announcements.AsNoTracking().Where(a => a.ShowUntil >= today).OrderByDescending(a => a.Id).Take(3).ToListAsync();
        var weekStart = end.AddDays(-6);
        var weekUtc = clock.ToUtc(weekStart.ToDateTime(TimeOnly.MinValue));
        var week = await invoices.Where(i => i.CreatedDate >= weekUtc && i.CreatedDate < toUtc).Select(i => new { i.CreatedDate, Total = i.Total - i.Credited }).ToListAsync();
        var trend = Enumerable.Range(0, 7).Select(n => weekStart.AddDays(n))
            .Select(d => new Figure(d.ToString(Prefs.DayMonth), week.Where(i => DateOnly.FromDateTime(clock.ToLocal(i.CreatedDate)) == d).Sum(i => i.Total))).ToList();

        var low = await db.Stocks.AsNoTracking().Where(s => s.Quantity <= s.Product!.MinimumStock && (branchId == null || s.BranchId == branchId))
            .Select(s => new { s.Product!.Name, s.BranchId, s.Quantity }).Take(20).ToListAsync();

        var todayUtc = clock.ToUtc(today.ToDateTime(TimeOnly.MinValue));
        var tomorrowUtc = clock.ToUtc(today.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var monthStart = clock.ToUtc(new DateTime(today.Year, today.Month, 1));
        var yearStart = clock.ToUtc(new DateTime(today.Year, 1, 1));
        async Task<decimal> SalesSince(DateTime since) => await invoices.Where(i => i.CreatedDate >= since && i.CreatedDate < tomorrowUtc).SumAsync(i => i.Total - i.Credited);
        var customersBefore = db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate < fromUtc && i.CustomerId != null).Select(i => i.CustomerId);
        var visiting = period.Where(i => i.CustomerId != null).Select(i => i.CustomerId).Distinct();
        var customers = db.Customers.AsNoTracking();
        if (branchId is not null)
            customers = customers.Where(c => visiting.Contains(c.Id) || appointments.Any(a => a.CustomerId == c.Id));
        var profit = (await reports.RunAsync("profit", start, end, branchId)).Rows.ToDictionary(r => (string)r[0]!, r => Convert.ToDecimal(r[1]));
        var soon = Enumerable.Range(0, 7).Select(n => today.AddDays(n)).ToList();
        var birthdayRows = await customers.Where(c => c.DateOfBirth != null).Select(c => new { c.FullName, c.DateOfBirth }).ToListAsync(ct);
        var endingBy = today.AddDays(14);
        var ending = await db.Memberships.AsNoTracking().Where(m => m.Status == MembershipStatus.Active && m.EndsOn >= today && m.EndsOn <= endingBy
                && customers.Any(c => c.Id == m.CustomerId))
            .Select(m => new { m.Customer!.FullName, Plan = m.Plan!.Name, m.EndsOn }).OrderBy(m => m.EndsOn).Take(10).ToListAsync();
        int Count(params AppointmentStatus[] wanted) => statuses.Where(s => wanted.Contains(s.Key)).Sum(s => s.Count);
        return View(new OwnerDashboard(start, end, branchId, branches,
            sales.Sum(s => s.Total), sales.Sum(s => s.Total - s.Paid), sales.Sum(s => s.Count),
            statuses.Sum(s => s.Count), Count(AppointmentStatus.Completed),
            Count(AppointmentStatus.Pending, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.Waiting, AppointmentStatus.InProgress),
            await customers.CountAsync(c => c.CreatedDate >= fromUtc && c.CreatedDate < toUtc, ct),
            await db.Employees.CountAsync(e => e.IsActive && (branchId == null || e.BranchId == branchId)),
            modes.Select(m => new Figure(m.Key.ToString(), m.Sum)).ToList(), trend,
            services.Select(s => new Figure(s.Key, s.Sum)).ToList(),
            staff.Select(s => new Figure(names.GetValueOrDefault(s.Key!.Value, "-"), s.Sum)).ToList(),
            sales.Select(s => new Figure(branchNames.GetValueOrDefault(s.BranchId, "Branch"), s.Total)).ToList(),
            low.Select(l => $"{l.Name} ({branchNames.GetValueOrDefault(l.BranchId, "Branch")}): {l.Quantity:0.##} left").ToList())
        {
            Today = await SalesSince(todayUtc), Month = await SalesSince(monthStart), Year = await SalesSince(yearStart),
            Upcoming = await db.Appointments.CountAsync(a => a.StartUtc >= clock.UtcNow && (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Confirmed) && (branchId == null || a.BranchId == branchId), ct),
            WalkInBills = await period.CountAsync(i => i.AppointmentId == null),
            WalkInAppointments = await appointments.CountAsync(a => a.IsWalkIn && a.Status != AppointmentStatus.Cancelled, ct),
            VisitingCustomers = await visiting.CountAsync(ct),
            Returning = await visiting.CountAsync(id => customersBefore.Contains(id), ct),
            TopProducts = products.Select(p => new Figure(p.Key, p.Sum)).ToList(),
            PresentToday = await db.Attendances.CountAsync(a => a.Date == today && a.Status != AttendanceStatus.Rejected && (branchId == null || a.BranchId == branchId)),
            Expenses = -profit.GetValueOrDefault("Expenses"), GrossProfit = profit.GetValueOrDefault("Gross profit"), NetProfit = profit.GetValueOrDefault("Net profit"),
            Birthdays = birthdayRows.Where(c => soon.Any(d => d.Month == c.DateOfBirth!.Value.Month && d.Day == c.DateOfBirth.Value.Day))
                .OrderBy(c => c.DateOfBirth!.Value.Month * 100 + c.DateOfBirth.Value.Day).Select(c => $"{c.FullName}, {c.DateOfBirth!.Value.ToString("dd MMM")}").Take(10).ToList(),
            MembershipsEnding = ending.Select(m => $"{m.FullName}: {m.Plan} ends {m.EndsOn.ToString(Prefs.DayMonth)}").ToList(),
            Subscription = await subscriptions.GetStatusAsync(TenantId)
        });
    }
}

public class BranchInput
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(20)] public string? Phone { get; set; }
    [Display(Name = "Opens at")] public TimeOnly OpensAt { get; set; } = new(9, 0);
    [Display(Name = "Closes at")] public TimeOnly ClosesAt { get; set; } = new(21, 0);
    [EmailAddress] public string? Email { get; set; }
    [Display(Name = "Manager")] public int? ManagerId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class BranchesController(AppDbContext db, SubscriptionService subscriptions) : OwnerController
{
    public async Task<IActionResult> Index(int? id)
    {
        var rows = await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
        var b = rows.FirstOrDefault(x => x.Id == id);
        ViewBag.Input = b is null ? new BranchInput() : new BranchInput { Id = b.Id, Name = b.Name, Address = b.Address, Phone = b.Phone, OpensAt = b.OpensAt, ClosesAt = b.ClosesAt, Email = b.Email, ManagerId = b.ManagerId, IsActive = b.IsActive };
        ViewBag.Staff = await db.Employees.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync();
        return View(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Save(BranchInput input)
    {
        if (!ModelState.IsValid || input.ClosesAt <= input.OpensAt) throw new BusinessException("Enter a name, and a closing time after the opening time.");
        var branch = input.Id == 0 ? new Branch() : await db.Branches.SingleOrDefaultAsync(b => b.Id == input.Id);
        if (branch is null) return NotFound();
        if (input.Id == 0)
        {
            await subscriptions.EnsureWithinLimitAsync(TenantId, s => s.MaxBranches, await db.Branches.CountAsync(), "branches");
            db.Branches.Add(branch);
        }
        (branch.Name, branch.Address, branch.Phone, branch.OpensAt, branch.ClosesAt) = (input.Name.Trim(), input.Address, input.Phone, input.OpensAt, input.ClosesAt);
        if (input.ManagerId is int manager && !await db.Employees.AnyAsync(e => e.Id == manager)) return NotFound();
        if (!input.IsActive && !await db.Branches.AnyAsync(b => b.Id != input.Id && b.IsActive)) throw new BusinessException("Keep at least one branch open.");
        (branch.Email, branch.ManagerId, branch.IsActive) = (input.Email, input.ManagerId, input.IsActive);
        await db.SaveChangesAsync();
        return Done("Branch saved.");
    }
}

public class ServiceInput
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(60)] public string Category { get; set; } = "";
    [Range(5, 600), Display(Name = "Minutes")] public int DurationMinutes { get; set; } = 30;
    [Range(0, 1_000_000)] public decimal Price { get; set; }
    [Range(0, 100), Display(Name = "GST %")] public decimal GstPercent { get; set; } = 18;
    [Range(7, 730), Display(Name = "Come back after (days)")] public int? RebookAfterDays { get; set; }
    [Display(Name = "Available")] public bool IsActive { get; set; } = true;
    [StringLength(500)] public string? Description { get; set; }
    [StringLength(20)] public string Gender { get; set; } = "Unisex";
    [Range(0, 100), Display(Name = "Discount %")] public decimal DiscountPercent { get; set; }
    [Range(0, 10000), Display(Name = "Bonus points")] public int BonusPoints { get; set; }
    public List<int> Combo { get; set; } = [];
    public IFormFile? Image { get; set; }
}

[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:services")]
public class ServicesController(AppDbContext db, FileService files, SubscriptionService subscriptions) : SalonController
{
    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var service = await db.Services.SingleOrDefaultAsync(s => s.Id == id);
        if (service is null) return NotFound();
        (service.IsDeleted, service.IsActive) = (true, false);
        db.Audit("Service deleted", service.Name);
        await db.SaveChangesAsync();
        return Done("Service removed. Past bills keep its name.");
    }

    public async Task<IActionResult> Index(int? id)
    {
        var rows = await db.Services.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync();
        var s = rows.FirstOrDefault(x => x.Id == id);
        ViewBag.Input = s is null ? new ServiceInput() : new ServiceInput { Id = s.Id, Name = s.Name, Category = s.Category, DurationMinutes = s.DurationMinutes, Price = s.Price, GstPercent = s.GstPercent, RebookAfterDays = s.RebookAfterDays, IsActive = s.IsActive,
            Description = s.Description, Gender = s.Gender, DiscountPercent = s.DiscountPercent, BonusPoints = s.BonusPoints,
            Combo = s.ComboServiceIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList() };
        ViewBag.Categories = (await db.Categories.Where(c => c.Kind == "service").Select(c => c.Name).ToListAsync()).Union(rows.Select(x => x.Category)).Order().ToList();
        return View(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Save(ServiceInput i)
    {
        if (!ModelState.IsValid) throw new BusinessException("Check the service details.");
        var service = i.Id == 0 ? new SalonService() : await db.Services.SingleOrDefaultAsync(s => s.Id == i.Id);
        if (service is null) return NotFound();
        (service.Name, service.Category, service.DurationMinutes) = (i.Name.Trim(), i.Category.Trim(), i.DurationMinutes);
        (service.Price, service.GstPercent, service.IsActive) = (i.Price, i.GstPercent, i.IsActive);
        service.RebookAfterDays = i.RebookAfterDays;
        (service.Description, service.Gender, service.DiscountPercent, service.BonusPoints) = (i.Description?.Trim(), i.Gender, i.DiscountPercent, i.BonusPoints);
        var parts = await db.Services.Where(x => i.Combo.Contains(x.Id) && x.Id != i.Id && x.ComboServiceIds == "").Select(x => x.Id).ToListAsync();
        service.ComboServiceIds = string.Join(',', parts);
        if (i.Id == 0) db.Services.Add(service);
        if (!await db.Categories.AnyAsync(c => c.Kind == "service" && c.Name == service.Category)) db.Categories.Add(new Category { Kind = "service", Name = service.Category });
        await db.SaveChangesAsync();
        if (i.Image is not null)
        {
            var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
            service.PhotoFileId = (await files.SaveAsync(TenantId, FileKinds.Service, service.Id, i.Image.FileName, i.Image.OpenReadStream(), limit)).Id;
            await db.SaveChangesAsync();
        }
        return Done("Service saved.");
    }
}
