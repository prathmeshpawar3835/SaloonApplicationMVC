using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

/// <summary>Orders customers placed on the shop, for the people at the desk. Completing one bills it through the normal till.</summary>
[Authorize(Policy = Policies.Billing), RequireFeature(Features.Billing)]
public class ShopOrdersController(AppDbContext db, ShopService shop, ITenantContext tenant) : Controller
{
    public async Task<IActionResult> Index(string status = "open")
    {
        var query = db.ShopOrders.AsNoTracking().Include(o => o.Customer).Include(o => o.Lines).AsQueryable();
        query = status switch
        {
            "done" => query.Where(o => o.Status == ShopOrderStatus.Completed),
            "cancelled" => query.Where(o => o.Status == ShopOrderStatus.Cancelled),
            "all" => query,
            _ => query.Where(o => o.Status == ShopOrderStatus.Placed || o.Status == ShopOrderStatus.Confirmed || o.Status == ShopOrderStatus.Ready)
        };
        ViewBag.Status = status;
        ViewBag.Branches = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.Id, b => b.Name);
        ViewBag.Modes = (await db.Tenants.AsNoTracking().Where(t => t.Id == tenant.TenantId).Select(t => t.PaymentMethods).SingleAsync())
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Where(mode => Enum.TryParse<PaymentMode>(mode, out var value) && value.IsMoney() && value != PaymentMode.Online).ToArray();
        return View(await query.OrderByDescending(o => o.Id).Take(100).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Move(int id, ShopOrderStatus status, string? mode, string? note, string tab = "open")
    {
        PaymentMode? payment = Enum.TryParse<PaymentMode>(mode, out var m) && m.IsMoney() ? m : null;
        await shop.SetStatusAsync(id, status, payment, note);
        TempData["Success"] = status == ShopOrderStatus.Completed ? "Order billed and handed over. The stock was reduced by the bill." : "Order updated.";
        return RedirectToAction(nameof(Index), new { status = tab });
    }
}
