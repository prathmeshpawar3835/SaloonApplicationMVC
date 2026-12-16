using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.SuperAdmin.Controllers;

public record SystemScreen(IReadOnlyList<BackupRun> Backups, IReadOnlyList<AuditLog> Audit, IReadOnlyList<LoginEvent> Logins,
    IReadOnlyDictionary<int, string> Salons, string? Search, int? SalonId, int Page, int Total);

/// <summary>Backups, the platform-wide audit trail and sign-in history.</summary>
[Area("SuperAdmin"), Authorize(Roles = Roles.SuperAdmin)]
public class SystemController(AppDbContext db, BackupService backups) : Controller
{
    public async Task<IActionResult> Index(string? q, int? salonId, int page = 1)
    {
        var audit = db.AuditLogs.AsNoTracking().Where(a => salonId == null || a.TenantId == salonId);
        if (!string.IsNullOrWhiteSpace(q)) audit = audit.Where(a => a.Action.Contains(q) || a.UserName!.Contains(q) || a.Details!.Contains(q));
        page = Math.Max(1, page);
        return View(new SystemScreen(
            await db.BackupRuns.AsNoTracking().OrderByDescending(r => r.Id).Take(20).ToListAsync(),
            await audit.OrderByDescending(a => a.Id).Skip((page - 1) * 50).Take(50).ToListAsync(),
            await db.Logins.AsNoTracking().Where(l => salonId == null || l.TenantId == salonId).OrderByDescending(l => l.Id).Take(30).ToListAsync(),
            await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name),
            q, salonId, page, await audit.CountAsync()));
    }

    [HttpPost]
    public async Task<IActionResult> Backup()
    {
        var run = await backups.RunAsync("Manual");
        TempData[run.Succeeded ? "Success" : "Error"] = run.Succeeded ? "Backup taken and verified." : "Backup failed: " + run.Error;
        return RedirectToAction(nameof(Index));
    }
}
