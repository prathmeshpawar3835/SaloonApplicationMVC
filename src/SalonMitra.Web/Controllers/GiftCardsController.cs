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

public record GiftCardsPage(IReadOnlyList<GiftCard> Cards, IReadOnlyList<Branch> Branches, decimal Outstanding, decimal WalletTotal, GiftCardLookup? Found, string? Query, string Filter);

/// <summary>Selling gift cards, checking a card's balance and looking after the money customers have paid in advance.</summary>
[Authorize(Policy = Policies.Billing), RequireFeature(Features.Billing)]
public class GiftCardsController(AppDbContext db, StoredValueService stored, ITenantContext tenant, SalonClock clock, CustomerService customers) : Controller
{
    public async Task<IActionResult> Index(string? code, string filter = "active")
    {
        var today = clock.Today;
        var query = db.GiftCards.AsNoTracking();
        query = filter switch
        {
            "all" => query,
            "used" => query.Where(c => c.Balance == 0 && !c.IsCancelled),
            "expired" => query.Where(c => c.ExpiresOn != null && c.ExpiresOn < today && c.Balance > 0 && !c.IsCancelled),
            "cancelled" => query.Where(c => c.IsCancelled),
            _ => query.Where(c => c.Balance > 0 && !c.IsCancelled && (c.ExpiresOn == null || c.ExpiresOn >= today))
        };
        var cards = await query.OrderByDescending(c => c.Id).Take(200).ToListAsync();
        var mine = tenant.BranchId;
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).ToListAsync();
        var owed = await db.GiftCards.Where(c => !c.IsCancelled && (c.ExpiresOn == null || c.ExpiresOn >= today)).SumAsync(c => (decimal?)c.Balance) ?? 0;
        var wallets = await db.WalletEntries.SumAsync(e => (decimal?)e.Amount) ?? 0;
        GiftCardLookup? found = null;
        if (!string.IsNullOrWhiteSpace(code))
        {
            try { found = await stored.LookupAsync(code); }
            catch (BusinessException ex) { ViewBag.LookupError = ex.Message; }
        }
        return View(new GiftCardsPage(cards, branches, owed, wallets, found, code, filter));
    }

    [HttpPost]
    public async Task<IActionResult> Sell(int branchId, decimal value, PaymentMode mode, string? recipientName, string? recipientMobile, DateOnly? expires, string? note, int? buyerId)
    {
        var card = await stored.SellAsync(tenant.BranchId ?? branchId, value, mode, recipientName, recipientMobile, buyerId, expires, note);
        return RedirectToAction(nameof(Card), new { id = card.Id });
    }

    /// <summary>The card with its code, ready to print and hand over.</summary>
    public async Task<IActionResult> Card(int id)
    {
        var card = await db.GiftCards.AsNoTracking().Include(c => c.Entries).SingleOrDefaultAsync(c => c.Id == id);
        return card is null ? NotFound() : View(card);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        await stored.CancelCardAsync(id);
        TempData["Success"] = "Gift card cancelled. Give the money back to the buyer.";
        return RedirectToAction(nameof(Card), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ToWallet(string code, int? customerId, string? newName, string? newMobile)
    {
        var customer = await customers.ResolveAsync(customerId, newName, newMobile);
        await stored.MoveToWalletAsync(code, customer);
        TempData["Success"] = "The rest of the card was added to the customer's wallet.";
        return RedirectToAction("Ledger", "Customers", new { id = customer });
    }

    [HttpPost]
    public async Task<IActionResult> TopUp(int customerId, int branchId, decimal amount, PaymentMode mode, string? note)
    {
        await stored.TopUpAsync(customerId, tenant.BranchId ?? branchId, amount, mode, note);
        TempData["Success"] = $"{amount:0.00} added to the wallet.";
        return RedirectToAction("Ledger", "Customers", new { id = customerId });
    }
}
