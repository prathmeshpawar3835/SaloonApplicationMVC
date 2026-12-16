using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record RebookPage(IReadOnlyList<RebookDue> Due, bool Auto, bool CanSend);

/// <summary>Customers who are due to come back, with one tap to message them or note that they were called.</summary>
[Authorize(Policy = Policies.Customers), RequireFeature(Features.Customers)]
public class RebookController(AppDbContext db, RebookService rebook, ITenantContext tenant) : Controller
{
    public async Task<IActionResult> Index() =>
        View(new RebookPage(await rebook.DueAsync(), await db.Tenants.AsNoTracking().Where(t => t.Id == tenant.TenantId).Select(t => t.AutoRebookPrompts).SingleAsync(), rebook.Channel is not null));

    [HttpPost]
    public async Task<IActionResult> Send(int customerId, int serviceId)
    {
        await rebook.SendAsync(customerId, serviceId);
        TempData["Success"] = "Message queued.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Contacted(int customerId, int serviceId)
    {
        await rebook.MarkContactedAsync(customerId, serviceId);
        TempData["Success"] = "Marked as contacted. They will not be listed again for 30 days.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Auto(bool on)
    {
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenant.TenantId);
        salon.AutoRebookPrompts = on;
        db.Audit("Settings changes", "Automatic rebooking messages " + (on ? "on" : "off"));
        await db.SaveChangesAsync();
        TempData["Success"] = on ? "Customers who are due will be messaged automatically." : "Automatic messages are off.";
        return RedirectToAction(nameof(Index));
    }
}
