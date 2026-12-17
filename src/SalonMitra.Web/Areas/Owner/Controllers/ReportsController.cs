using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record ReportScreen(string? Key, DateOnly From, DateOnly To, int? BranchId, IReadOnlyList<Branch> Branches, Report? Report, int Page, Report? Previous = null);

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Reports)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:reports")]
public class ReportsController(AppDbContext db, ReportService reports, SalonClock clock) : SalonController
{
    public async Task<IActionResult> Index(string? key, DateOnly? from, DateOnly? to, int? branchId, string? format, int page = 1)
    {
        var end = to ?? clock.Today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        var report = key is null ? null : await reports.RunAsync(key, start, end, branchId);
        if (report is not null && format is "xlsx" or "pdf")
        {
            if (!User.IsInRole(SalonMitra.Infrastructure.Identity.Roles.Owner) && !User.HasClaim(SalonMitra.Infrastructure.Identity.Permissions.ClaimType, SalonMitra.Infrastructure.Identity.Permissions.Export)) return Forbid();
            db.Audit("Data export", $"{key} {start:yyyy-MM-dd} to {end:yyyy-MM-dd} as {format}");
            await db.SaveChangesAsync();
            var name = $"{key}-{start:yyyyMMdd}-{end:yyyyMMdd}.{format}";
            if (format == "xlsx") return File(ReportExport.Excel(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name);
            var salon = await db.Tenants.AsNoTracking().Where(t => t.Id == TenantId).Select(t => t.Name).SingleAsync();
            return File(ReportExport.Pdf(report, salon, $"{start.ToString(Prefs.Date)} to {end.ToString(Prefs.Date)}"), "application/pdf", name);
        }
        // The same report over the equal stretch just before, only for reports that follow the date range, so the page can show real growth figures.
        Report? previous = null;
        if (report is not null && key is "sales-day" or "sales-month" or "sales-year" or "services" or "products" or "customers" or "staff" or "branches" or "payments" or "discounts" or "refunds" or "expenses" or "purchases")
        {
            var days = end.DayNumber - start.DayNumber + 1;
            var prevEnd = start.AddDays(-1);
            previous = await reports.RunAsync(key!, prevEnd.AddDays(1 - days), prevEnd, branchId);
        }
        return View(new ReportScreen(key, start, end, branchId, await db.Branches.AsNoTracking().ToListAsync(), report, Math.Max(1, page), previous));
    }
}
