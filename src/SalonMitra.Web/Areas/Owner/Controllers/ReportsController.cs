using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record ReportScreen(string? Key, DateOnly From, DateOnly To, int? BranchId, IReadOnlyList<Branch> Branches, Report? Report,
    int Page, string? Query, bool BranchRestricted, Report? Previous = null)
{
    public const int PageSize = 100;
}

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Reports)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = "perm:reports")]
public class ReportsController(AppDbContext db, ReportService reports, SalonClock clock) : SalonController
{
    public async Task<IActionResult> Index(string? key, DateOnly? from, DateOnly? to, int? branchId, string? format, string? q,
        int page = 1, CancellationToken ct = default)
    {
        var assignedBranch = db.CurrentBranchId;
        if (assignedBranch is int assigned && (branchId is int requested && requested != assigned
            || key is not null && ReportService.RequiresSalonWideScope(key))) return Forbid();
        branchId ??= assignedBranch;
        var branches = await db.Branches.AsNoTracking().Where(b => assignedBranch == null || b.Id == assignedBranch)
            .OrderBy(b => b.Name).ToListAsync(ct);
        if (branchId is int selected && !branches.Any(b => b.Id == selected)) return NotFound();
        q = q?.Trim();
        if (!ModelState.IsValid || q?.Length > 100) return BadRequest();
        Report Filter(Report source) => string.IsNullOrEmpty(q) ? source : source with
        {
            Rows = source.Rows.Where(row => row.Any(cell => ReportExport.Text(cell).Contains(q, StringComparison.CurrentCultureIgnoreCase))).ToList()
        };

        var end = to ?? clock.Today;
        var start = from ?? new DateOnly(end.Year, end.Month, 1);
        var report = key is null ? null : Filter(await reports.RunAsync(key, start, end, branchId));
        if (report is not null && format is "xlsx" or "pdf")
        {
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
            if (start.DayNumber >= days)
            {
                var prevEnd = start.AddDays(-1);
                previous = Filter(await reports.RunAsync(key!, prevEnd.AddDays(1 - days), prevEnd, branchId));
            }
        }
        var pageCount = report is null ? 1 : (report.Rows.Count + ReportScreen.PageSize - 1) / ReportScreen.PageSize;
        return View(new ReportScreen(key, start, end, branchId, branches, report, Math.Clamp(page, 1, Math.Max(1, pageCount)), q, assignedBranch != null, previous));
    }
}
