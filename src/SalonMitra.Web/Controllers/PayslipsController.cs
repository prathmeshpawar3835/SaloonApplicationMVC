using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Web.Controllers;

[Authorize(Roles = Roles.Owner + "," + Roles.Employee)]
public class PayslipsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Details(int id)
    {
        var query = db.Payslips.AsNoTracking().Include(p => p.Employee).ThenInclude(e => e!.Branch).Where(p => p.Id == id);
        // Staff see only their own, and only once approved.
        if (!User.IsInRole(Roles.Owner))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            query = query.Where(p => p.Employee!.UserId == userId && p.Status != Domain.Enums.PayslipStatus.Draft);
        }
        var slip = await query.SingleOrDefaultAsync();
        return slip is null ? NotFound() : View(slip);
    }

    public async Task<IActionResult> Pdf(int id)
    {
        if (await Details(id) is not ViewResult { Model: Domain.Entities.Payslip slip }) return NotFound();
        var salon = await db.Tenants.AsNoTracking().Where(t => t.Id == slip.TenantId).Select(t => t.Name).SingleAsync();
        var rows = new (string, decimal)[]
        {
            ("Basic", slip.Basic), ("Unpaid leave", -slip.LeaveDeduction), ("Overtime", slip.Overtime), ("Allowance", slip.Allowance), ("Commission", slip.Commission),
            ("Incentive", slip.Incentive), ("Bonus", slip.Bonus), ("Deductions", -slip.OtherDeduction), ("Advance recovered", -slip.AdvanceRecovery), ("Net pay", slip.Net)
        };
        var month = new DateOnly(slip.Year, slip.Month, 1).ToString("MMMM yyyy");
        var report = new SalonMitra.Infrastructure.Services.Report($"Payslip: {slip.Employee!.FullName}, {month}", ["Item", "Amount"],
            rows.Select(r => new object?[] { r.Item1, r.Item2.ToString("N2") }).ToList(),
            $"Days present {slip.DaysPresent:0.#}, paid leave {slip.PaidLeaveDays:0.#}, unpaid leave {slip.UnpaidLeaveDays:0.#}, hours {slip.HoursWorked:0.#}. Status {slip.Status}.");
        return File(SalonMitra.Web.Infrastructure.ReportExport.Pdf(report, salon, month), "application/pdf", $"payslip-{slip.Year}-{slip.Month:00}.pdf");
    }
}
