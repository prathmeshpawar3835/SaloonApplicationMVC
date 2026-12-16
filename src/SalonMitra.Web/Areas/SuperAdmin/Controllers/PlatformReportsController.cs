using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.SuperAdmin.Controllers;

public record PlatformReportScreen(string Key, DateOnly From, DateOnly To, Report Report);

public class PlatformReportsController(AppDbContext db, SalonClock clock) : SuperAdminController
{
    public async Task<IActionResult> Index(string key = "revenue", DateOnly? from = null, DateOnly? to = null, string? format = null)
    {
        var end = to ?? clock.Today;
        var start = from ?? new DateOnly(end.Year, 1, 1);
        var a = clock.ToUtc(start.ToDateTime(TimeOnly.MinValue));
        var b = clock.ToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var salons = await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id);
        Report report;
        switch (key)
        {
            case "growth":
                var created = salons.Values.Where(t => t.CreatedDate >= a && t.CreatedDate < b).Select(t => clock.ToLocal(t.CreatedDate).ToString("yyyy-MM")).ToList();
                report = new("Salon growth", ["Month", "New salons"], created.GroupBy(m => m).OrderBy(g => g.Key).Select(g => new object?[] { g.Key, g.Count() }).ToList());
                break;
            case "expiry":
                var rows = await SalonQueries.RowsAsync(db, clock.Today);
                report = new("Subscription expiry", ["Salon", "Code", "Plan", "Ends", "State"], rows.Where(r => r.Subscription?.EndsOn is DateOnly e && e >= start && e <= end)
                    .OrderBy(r => r.Subscription!.EndsOn).Select(r => new object?[] { r.Tenant.Name, r.Tenant.Code, r.Subscription!.Plan?.Name, r.Subscription.EndsOn!.Value, r.State.ToString() }).ToList());
                break;
            default:
                key = "revenue";
                var paid = await db.SubscriptionInvoices.AsNoTracking().Include(i => i.Plan).Where(i => i.Status == InvoicePaymentStatus.Paid && i.PaidUtc >= a && i.PaidUtc < b).OrderBy(i => i.PaidUtc).ToListAsync();
                report = new("Subscription revenue", ["Paid on", "Salon", "Plan", "Before tax", "Tax", "Total"], paid.Select(i =>
                    new object?[] { DateOnly.FromDateTime(clock.ToLocal(i.PaidUtc!.Value)), salons.GetValueOrDefault(i.TenantId)?.Name, i.Plan?.Name, i.Total - i.Tax, i.Tax, i.Total }).ToList());
                break;
        }
        if (format is "xlsx" or "pdf")
        {
            db.Audit("Data export", $"Platform {key} as {format}");
            await db.SaveChangesAsync();
            var name = $"{key}-{start:yyyyMMdd}-{end:yyyyMMdd}.{format}";
            return format == "xlsx"
                ? File(ReportExport.Excel(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name)
                : File(ReportExport.Pdf(report, "SalonMitra", $"{start:dd MMM yyyy} to {end:dd MMM yyyy}"), "application/pdf", name);
        }
        return View(new PlatformReportScreen(key, start, end, report));
    }
}
