using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record OffersScreen(IReadOnlyList<MembershipPlan> Plans, IReadOnlyList<CustomerMembership> Sold, IReadOnlyList<Coupon> Coupons,
    IReadOnlyList<SalonService> Services, Tenant Salon);

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Memberships)]
public class OffersController(AppDbContext db, SalonClock clock) : OwnerController
{
    public async Task<IActionResult> Index() => View(new OffersScreen(
        await db.MembershipPlans.AsNoTracking().OrderBy(p => p.Name).ToListAsync(),
        await db.Memberships.AsNoTracking().Include(m => m.Customer).Include(m => m.Plan).OrderByDescending(m => m.Id).Take(200).ToListAsync(),
        await db.Coupons.AsNoTracking().OrderBy(c => c.Code).ToListAsync(),
        await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(),
        await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId)));

    [HttpPost]
    public async Task<IActionResult> AddPlan(string name, decimal price, decimal gstPercent, int validityDays, int? serviceId, int? sessions, decimal discountPercent)
    {
        if (string.IsNullOrWhiteSpace(name) || price < 0 || gstPercent is < 0 or > 100 || validityDays is < 1 or > 3650 || sessions < 1 || discountPercent is < 0 or > 100)
            throw new BusinessException("Check the membership details.");
        if (serviceId is not null && !await db.Services.AnyAsync(s => s.Id == serviceId)) return NotFound();
        if (serviceId is null && discountPercent == 0) throw new BusinessException("Choose a service for a package, or give a discount percentage.");
        db.MembershipPlans.Add(new MembershipPlan { Name = name.Trim(), Price = price, GstPercent = gstPercent, ValidityDays = validityDays,
            ServiceId = serviceId, Sessions = serviceId is null ? null : sessions, DiscountPercent = serviceId is null ? discountPercent : 0 });
        await db.SaveChangesAsync();
        return Done("Membership plan added.");
    }

    [HttpPost]
    public async Task<IActionResult> TogglePlan(int id)
    {
        var plan = await db.MembershipPlans.SingleOrDefaultAsync(p => p.Id == id);
        if (plan is null) return NotFound();
        plan.IsActive = !plan.IsActive;
        await db.SaveChangesAsync();
        return Done("Plan updated.");
    }

    [HttpPost]
    public async Task<IActionResult> Membership(int id, MembershipStatus status)
    {
        var m = await db.Memberships.SingleOrDefaultAsync(x => x.Id == id);
        if (m is null) return NotFound();
        var today = clock.Today;
        switch (m.Status, status)
        {
            case (MembershipStatus.Active, MembershipStatus.Frozen) when m.EndsOn >= today:
                m.FrozenOn = today;
                break;
            case (MembershipStatus.Frozen, MembershipStatus.Active):
                // The days spent frozen are given back.
                m.EndsOn = m.EndsOn.AddDays(today.DayNumber - m.FrozenOn!.Value.DayNumber);
                m.FrozenOn = null;
                break;
            case (not MembershipStatus.Cancelled, MembershipStatus.Cancelled):
                break;
            default:
                throw new BusinessException("That change is not possible.");
        }
        m.Status = status;
        db.Audit("Membership " + status, $"Membership {m.Id}");
        await db.SaveChangesAsync();
        return Done("Membership updated.");
    }

    [HttpPost]
    public async Task<IActionResult> AddCoupon(string code, decimal percent, decimal amount, decimal minimumBill, DateOnly validFrom, DateOnly validTo, int? maxUses)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 20 || percent is < 0 or > 100 || amount < 0 || (percent > 0) == (amount > 0) || minimumBill < 0 || validTo < validFrom || maxUses < 1)
            throw new BusinessException("Give a code, a date range, and either a percentage or an amount.");
        db.Coupons.Add(new Coupon { Code = code, Percent = percent, Amount = amount, MinimumBill = minimumBill, ValidFrom = validFrom, ValidTo = validTo, MaxUses = maxUses });
        await db.SaveChangesAsync();
        return Done("Coupon added.");
    }

    [HttpPost]
    public async Task<IActionResult> ToggleCoupon(int id)
    {
        var coupon = await db.Coupons.SingleOrDefaultAsync(c => c.Id == id);
        if (coupon is null) return NotFound();
        coupon.IsActive = !coupon.IsActive;
        await db.SaveChangesAsync();
        return Done("Coupon updated.");
    }

    [HttpPost]
    public async Task<IActionResult> Loyalty(decimal pointValue, int minimumPoints, decimal pointsPer100, int expiryMonths, int birthdayPoints, int referralPoints, int referredPoints)
    {
        if (pointValue < 0 || minimumPoints < 0 || pointsPer100 < 0 || expiryMonths is < 0 or > 120 || birthdayPoints < 0 || referralPoints < 0 || referredPoints < 0) throw new BusinessException("Values cannot be negative.");
        var salon = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        (salon.PointValue, salon.MinimumRedeemPoints) = (pointValue, minimumPoints);
        (salon.PointsPer100, salon.PointExpiryMonths, salon.BirthdayPoints, salon.ReferralPoints, salon.ReferredPoints) = (pointsPer100, expiryMonths, birthdayPoints, referralPoints, referredPoints);
        db.Audit("Settings changes", "Loyalty rules");
        await db.SaveChangesAsync();
        return Done("Loyalty rules saved.");
    }
}

public record AccountsScreen(DateOnly Month, int BranchId, IReadOnlyList<Branch> Branches, IReadOnlyList<Expense> Expenses, CashPosition Cash, IReadOnlyList<string> Categories);

[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:accounts")]
public class AccountsController(AppDbContext db, CashService cash, SalonClock clock, FileService files, SubscriptionService subscriptions) : SalonController
{
    public async Task<IActionResult> Index(int? branchId, DateOnly? month)
    {
        var first = month ?? clock.Today;
        first = new DateOnly(first.Year, first.Month, 1);
        var next = first.AddMonths(1);
        var branches = await db.Branches.AsNoTracking().ToListAsync();
        var selected = branches.Any(b => b.Id == branchId) ? branchId!.Value : branches.First().Id;
        return View(new AccountsScreen(first, selected, branches,
            await db.Expenses.AsNoTracking().Where(e => e.BranchId == selected && e.Date >= first && e.Date < next).OrderByDescending(e => e.Date).ToListAsync(),
            await cash.PositionAsync(selected, clock.Today),
            await db.Categories.Where(c => c.Kind == "expense").Select(c => c.Name).Union(db.Expenses.Select(e => e.Category)).OrderBy(n => n).ToListAsync()));
    }

    private IActionResult Back(int branchId, string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> AddExpense(int branchId, DateOnly date, string category, decimal amount, PaymentMode mode, string? note, bool monthly, IFormFile? attachment)
    {
        if (!mode.IsMoney()) throw new BusinessException("Choose cash, UPI, card, bank or online.");
        if (amount <= 0 || string.IsNullOrWhiteSpace(category) || date == default || date > clock.Today || !await db.Branches.AnyAsync(b => b.Id == branchId))
            throw new BusinessException("Enter a category, an amount and a date up to today.");
        // An expense entered by staff counts only after the owner approves it.
        var owner = User.IsInRole(SalonMitra.Infrastructure.Identity.Roles.Owner);
        var expense = new Expense { BranchId = branchId, Date = date, Category = category.Trim(), Amount = amount, Mode = mode, Note = note?.Trim(), Monthly = monthly,
            Status = owner ? ExpenseStatus.Approved : ExpenseStatus.Pending };
        db.Expenses.Add(expense);
        db.Audit("Expense", $"{category} {amount:0.00}");
        if (!owner) db.Notifications.Add(new Notification { Kind = "Accounts", Title = $"Expense to approve: {category.Trim()} {amount:0.00}", Url = $"/Owner/Accounts?branchId={branchId}" });
        await db.SaveChangesAsync();
        if (attachment is not null)
        {
            var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
            expense.AttachmentFileId = (await files.SaveAsync(TenantId, FileKinds.Expense, expense.Id, attachment.FileName, attachment.OpenReadStream(), limit)).Id;
            await db.SaveChangesAsync();
        }
        return Back(branchId, owner ? "Expense saved." : "Expense sent for approval.");
    }

    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)]
    public async Task<IActionResult> DecideExpense(int id, int branchId, ExpenseStatus status)
    {
        var expense = await db.Expenses.SingleOrDefaultAsync(e => e.Id == id);
        if (expense is null) return NotFound();
        expense.Status = status;
        db.Audit("Expense " + status.ToString().ToLowerInvariant(), $"{expense.Category} {expense.Amount:0.00}");
        await db.SaveChangesAsync();
        return Back(branchId, $"Expense {status.ToString().ToLowerInvariant()}.");
    }

    [HttpPost]
    public async Task<IActionResult> DeleteExpense(int id, int branchId)
    {
        var expense = await db.Expenses.SingleOrDefaultAsync(e => e.Id == id);
        if (expense is null) return NotFound();
        db.Expenses.Remove(expense);
        db.Audit("Expense removed", $"{expense.Category} {expense.Amount:0.00} {expense.Date:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        return Back(branchId, "Expense removed.");
    }

    /// <summary>Copies last month's expenses marked monthly that are not yet in this month.</summary>
    [HttpPost]
    public async Task<IActionResult> PostMonthly(int branchId)
    {
        var first = new DateOnly(clock.Today.Year, clock.Today.Month, 1);
        var previous = await db.Expenses.AsNoTracking().Where(e => e.BranchId == branchId && e.Monthly && e.Date >= first.AddMonths(-1) && e.Date < first).ToListAsync();
        var existing = await db.Expenses.AsNoTracking().Where(e => e.BranchId == branchId && e.Monthly && e.Date >= first).Select(e => new { e.Category, e.Amount }).ToListAsync();
        var fresh = previous.Where(p => !existing.Any(e => e.Category == p.Category && e.Amount == p.Amount)).ToList();
        db.Expenses.AddRange(fresh.Select(p => new Expense { BranchId = branchId, Date = clock.Today, Category = p.Category, Amount = p.Amount, Mode = p.Mode, Note = p.Note, Monthly = true,
            Status = User.IsInRole(SalonMitra.Infrastructure.Identity.Roles.Owner) ? ExpenseStatus.Approved : ExpenseStatus.Pending }));
        await db.SaveChangesAsync();
        return Back(branchId, $"{fresh.Count} monthly expenses added.");
    }

    [HttpPost] public async Task<IActionResult> Open(int branchId, decimal opening) { await cash.OpenAsync(branchId, opening); return Back(branchId, "Register opened."); }
    [HttpPost] public async Task<IActionResult> Entry(int branchId, decimal amount, string reason) { await cash.EntryAsync(branchId, amount, reason); return Back(branchId, "Cash entry saved."); }
    [HttpPost] public async Task<IActionResult> Close(int branchId, decimal counted, string? note) { await cash.CloseAsync(branchId, counted, note); return Back(branchId, "Register closed."); }
}
