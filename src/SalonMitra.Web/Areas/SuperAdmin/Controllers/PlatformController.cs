using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.SuperAdmin.Controllers;

public record PlatformScreen(IReadOnlyList<Announcement> Announcements, IReadOnlyList<Tenant> Salons, IReadOnlyList<AuditLog> Audit, ThemeSetting Theme);

public class PlatformController(AppDbContext db, UserManager<AppUser> users, ThemeService themes, SalonClock clock) : SuperAdminController
{
    public async Task<IActionResult> Index() => View(new PlatformScreen(
        await db.Announcements.AsNoTracking().OrderByDescending(a => a.Id).Take(20).ToListAsync(),
        await db.Tenants.AsNoTracking().OrderBy(t => t.Name).ToListAsync(),
        // Platform actions only; salon activity stays private to the salon.
        await db.AuditLogs.AsNoTracking().Where(a => a.TenantId == null || a.Action.StartsWith("Salon") || a.Action.StartsWith("Subscription")).OrderByDescending(a => a.Id).Take(100).ToListAsync(),
        await themes.GetAsync()));

    private IActionResult Done(string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> AddAdmin(string name, string email, string password)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email)) throw new BusinessException("Enter a name and an email.");
        var user = new AppUser { UserName = email.Trim(), Email = email.Trim(), FullName = name.Trim(), EmailConfirmed = false };
        OnboardingService.Ensure(await users.CreateAsync(user, password));
        OnboardingService.Ensure(await users.AddToRoleAsync(user, Roles.SuperAdmin));
        db.Audit("Platform team member added", email.Trim());
        await db.SaveChangesAsync();
        TempData["Success"] = "Added. They sign in on the Super Admin tab.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Announce(string title, string body, DateOnly showUntil)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body) || showUntil < clock.Today) throw new BusinessException("Enter a title, message and a future date.");
        db.Announcements.Add(new Announcement { Title = title.Trim(), Body = body.Trim(), ShowUntil = showUntil });
        // Every salon also gets it as a notification.
        foreach (var id in await db.Tenants.Select(t => t.Id).ToListAsync())
            db.Notifications.Add(new Notification { Kind = "System", TenantId = id, Title = title.Trim(), Url = "/Owner/Dashboard" });
        await db.SaveChangesAsync();
        return Done("Announcement published to all salons.");
    }

    [HttpPost]
    public async Task<IActionResult> ResetOwnerPassword(int tenantId, string password)
    {
        var owners = await users.GetUsersInRoleAsync(Roles.Owner);
        var owner = owners.FirstOrDefault(u => u.TenantId == tenantId);
        if (owner is null) return NotFound();
        OnboardingService.Ensure(await users.ResetPasswordAsync(owner, await users.GeneratePasswordResetTokenAsync(owner), password ?? ""));
        await users.SetLockoutEndDateAsync(owner, null);
        db.Audit("Salon owner password reset", owner.Email, tenantId);
        await db.SaveChangesAsync();
        return Done($"New temporary password set for {owner.Email}.");
    }

    [HttpPost]
    public async Task<IActionResult> Theme(ThemeSetting input)
    {
        await themes.SaveAsync(input);
        return Done("Platform default theme saved.");
    }
}
