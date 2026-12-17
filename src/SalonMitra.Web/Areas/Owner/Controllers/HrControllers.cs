using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record LeaveScreen(IReadOnlyList<LeaveRequest> Requests, IReadOnlyList<Holiday> Holidays, Tenant Salon);

[RequireFeature(Features.Staff)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:attendance")]
public class LeaveController(AppDbContext db, HrService hr, SalonClock clock) : SalonController
{
    public async Task<IActionResult> Index()
    {
        var yearStart = new DateOnly(clock.Today.Year, 1, 1);
        ViewBag.Branches = await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
        return View(new LeaveScreen(
            await db.Leaves.AsNoTracking().Include(l => l.Employee).OrderBy(l => l.Status).ThenByDescending(l => l.From).Take(200).ToListAsync(),
            await db.Holidays.AsNoTracking().Where(h => h.Date >= yearStart).OrderBy(h => h.Date).ToListAsync(),
            await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId)));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, LeaveStatus status)
    {
        await hr.DecideLeaveAsync(id, status);
        return Done($"Leave {status.ToString().ToLowerInvariant()}.");
    }

    [HttpPost]
    public async Task<IActionResult> AddHoliday(DateOnly date, string name, int? branchId)
    {
        if (date == default || string.IsNullOrWhiteSpace(name)) throw new BusinessException("Enter the date and name.");
        if (branchId is int b && !await db.Branches.AnyAsync(x => x.Id == b)) return NotFound();
        if (await db.Holidays.AnyAsync(h => h.Date == date && h.BranchId == branchId)) throw new BusinessException("That holiday is already listed.");
        db.Holidays.Add(new Holiday { Date = date, Name = name.Trim(), BranchId = branchId });
        await db.SaveChangesAsync();
        return Done("Holiday added.");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveHoliday(int id)
    {
        var holiday = await db.Holidays.SingleOrDefaultAsync(h => h.Id == id);
        if (holiday is null) return NotFound();
        db.Holidays.Remove(holiday);
        await db.SaveChangesAsync();
        return Done("Holiday removed.");
    }

    [HttpPost]
    public async Task<IActionResult> Rules(int casual, int sick, int paid, decimal overtimeRate)
    {
        if (casual < 0 || sick < 0 || paid < 0 || overtimeRate < 0) throw new BusinessException("Values cannot be negative.");
        var salon = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        (salon.CasualLeaveDays, salon.SickLeaveDays, salon.PaidLeaveDays, salon.OvertimeHourlyRate) = (casual, sick, paid, overtimeRate);
        db.Audit("Settings changes", "Leave and overtime rules");
        await db.SaveChangesAsync();
        return Done("Rules saved.");
    }
}

public record PayrollScreen(int Year, int Month, IReadOnlyList<Payslip> Payslips, IReadOnlyList<Domain.Entities.Employee> Staff, IReadOnlyList<SalaryAdvance> Advances);

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Payroll)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:salary")]
public class PayrollController(AppDbContext db, HrService hr, SalonClock clock) : SalonController
{
    /// <summary>Owners get the full screen; staff with only the salary permission get a read-only table.</summary>
    public async Task<IActionResult> Index(int? year, int? month)
    {
        var (y, m) = (year ?? clock.Today.Year, month ?? clock.Today.Month);
        return View(User.IsInRole(SalonMitra.Infrastructure.Identity.Roles.Owner) ? "Index" : "ReadOnly", new PayrollScreen(y, m,
            await db.Payslips.AsNoTracking().Include(p => p.Employee).Where(p => p.Year == y && p.Month == m).OrderBy(p => p.Employee!.FullName).ToListAsync(),
            await db.Employees.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync(),
            await db.Advances.AsNoTracking().Include(a => a.Employee).Where(a => a.Recovered < a.Amount).ToListAsync()));
    }

    private IActionResult Back(int year, int month, string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { year, month });
    }

    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Generate(int year, int month) => Back(year, month, $"{await hr.GenerateAsync(year, month)} payslips created.");
    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Adjust(int id, decimal bonus, decimal deduction, int year, int month) { await hr.AdjustAsync(id, bonus, deduction); return Back(year, month, "Payslip updated."); }
    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Delete(int id, int year, int month) { await hr.DeleteDraftAsync(id); return Back(year, month, "Draft removed."); }
    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Approve(int id, int year, int month) { await hr.ApproveAsync(id); return Back(year, month, "Payslip approved."); }
    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Pay(int id, PaymentMode mode, int year, int month) { await hr.PayAsync(id, mode); return Back(year, month, "Salary marked as paid."); }
    [HttpPost, Microsoft.AspNetCore.Authorization.Authorize(Roles = SalonMitra.Infrastructure.Identity.Roles.Owner)] public async Task<IActionResult> Advance(int employeeId, decimal amount) { await hr.GiveAdvanceAsync(employeeId, amount); return Done("Advance recorded."); }
}
