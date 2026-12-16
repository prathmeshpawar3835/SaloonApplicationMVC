using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record GiftCardLookup(GiftCard Card, string Status, bool Usable);

/// <summary>
/// Gift cards and the customer wallet. Money paid in is a debt of the salon until it is spent, so selling a card or
/// topping up a wallet is not revenue: revenue appears when the stored value pays a bill. Every change is a row, never an edit.
/// </summary>
public class StoredValueService(AppDbContext db, SalonClock clock)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string NormaliseCode(string? code) => new((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
    public static string Pretty(string code) => code.Length == 12 && code.StartsWith("GC") ? $"GC-{code[2..6]}-{code[6..10]}-{code[10..]}" : code;

    private static string NewCode()
    {
        var chars = new char[10];
        for (var i = 0; i < chars.Length; i++) chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return "GC" + new string(chars);
    }

    // ---- balances -----------------------------------------------------------------------------------------------

    public static async Task<decimal> WalletBalanceAsync(AppDbContext db, int customerId) =>
        await db.WalletEntries.Where(e => e.CustomerId == customerId).SumAsync(e => (decimal?)e.Amount) ?? 0;

    public Task<decimal> WalletBalanceAsync(int customerId) => WalletBalanceAsync(db, customerId);

    public async Task<GiftCardLookup> LookupAsync(string? code)
    {
        var key = NormaliseCode(code);
        var card = await db.GiftCards.AsNoTracking().SingleOrDefaultAsync(g => g.Code == key) ?? throw new BusinessException("No gift card with that code.");
        return new(card, StatusOf(card, clock.Today), StatusOf(card, clock.Today) == "Active");
    }

    public static string StatusOf(GiftCard card, DateOnly today) =>
        card.IsCancelled ? "Cancelled" : card.ExpiresOn is DateOnly e && e < today ? "Expired" : card.Balance <= 0 ? "Used up" : "Active";

    // ---- selling ------------------------------------------------------------------------------------------------

    public async Task<GiftCard> SellAsync(int branchId, decimal value, PaymentMode paidBy, string? recipientName, string? recipientMobile, int? buyerId, DateOnly? expires, string? note)
    {
        CheckMoney(value, paidBy);
        if (value > 100000) throw new BusinessException("A gift card can hold at most 1,00,000.");
        if (expires is DateOnly e && e <= clock.Today) throw new BusinessException("The expiry date must be in the future.");
        if (!await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive)) throw new BusinessException("Choose a branch.");
        if (buyerId is int b && !await db.Customers.AnyAsync(c => c.Id == b)) throw new BusinessException("Customer not found.");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var card = new GiftCard
            {
                Code = NewCode(), InitialValue = value, Balance = value, BranchId = branchId, SoldMode = paidBy, BoughtByCustomerId = buyerId, ExpiresOn = expires,
                RecipientName = Cut(recipientName, 100), RecipientMobile = Cut(recipientMobile, 20), Note = Cut(note, 300)
            };
            card.Entries.Add(new GiftCardEntry { Amount = value, Kind = GiftCardKind.Issued, Note = $"Paid by {paidBy}" });
            db.GiftCards.Add(card);
            try
            {
                db.Audit("Gift card sold", $"{Pretty(card.Code)} {value:0.00} by {paidBy}");
                await db.SaveChangesAsync();
                return card;
            }
            catch (DbUpdateException) when (attempt < 4) { db.Entry(card).State = EntityState.Detached; db.ChangeTracker.Clear(); }
        }
        throw new BusinessException("Could not make a unique code. Try again.");
    }

    public async Task CancelCardAsync(int cardId)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var card = await db.GiftCards.SingleOrDefaultAsync(g => g.Id == cardId) ?? throw new BusinessException("Gift card not found.");
        if (card.IsCancelled) throw new BusinessException("This card is already cancelled.");
        if (card.Balance != card.InitialValue) throw new BusinessException("Part of this card has been spent. Move the rest to a customer's wallet instead.");
        db.GiftCardEntries.Add(new GiftCardEntry { GiftCardId = card.Id, Amount = -card.Balance, Kind = GiftCardKind.Cancelled, Note = "Cancelled and money returned" });
        card.Balance = 0;
        card.IsCancelled = true;
        db.Audit("Gift card cancelled", $"{Pretty(card.Code)} {card.InitialValue:0.00} returned");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>Moves what is left on a card into a customer's wallet, so it never gets lost on a plastic card.</summary>
    public async Task MoveToWalletAsync(string code, int customerId)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var key = NormaliseCode(code);
        var card = await db.GiftCards.SingleOrDefaultAsync(g => g.Code == key) ?? throw new BusinessException("No gift card with that code.");
        if (StatusOf(card, clock.Today) != "Active") throw new BusinessException($"This card is {StatusOf(card, clock.Today).ToLowerInvariant()}.");
        if (!await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Customer not found.");
        var amount = card.Balance;
        db.GiftCardEntries.Add(new GiftCardEntry { GiftCardId = card.Id, Amount = -amount, Kind = GiftCardKind.MovedToWallet, Note = "Moved to wallet" });
        db.WalletEntries.Add(new WalletEntry { CustomerId = customerId, Amount = amount, Kind = WalletKind.GiftCardAdded, GiftCardId = card.Id, Note = $"From gift card {Pretty(card.Code)}" });
        card.Balance = 0;
        db.Audit("Gift card to wallet", $"{Pretty(card.Code)} {amount:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task TopUpAsync(int customerId, int branchId, decimal amount, PaymentMode paidBy, string? note)
    {
        CheckMoney(amount, paidBy);
        if (!await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Customer not found.");
        if (!await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive)) throw new BusinessException("Choose a branch.");
        db.WalletEntries.Add(new WalletEntry { CustomerId = customerId, BranchId = branchId, Amount = amount, Kind = WalletKind.TopUp, Mode = paidBy, Note = Cut(note, 200) });
        db.Audit("Wallet top-up", $"Customer {customerId} {amount:0.00} by {paidBy}");
        await db.SaveChangesAsync();
    }

    private static void CheckMoney(decimal amount, PaymentMode mode)
    {
        if (amount <= 0 || amount != BillingCalculator.Round(amount)) throw new BusinessException("Enter an amount greater than zero, with at most two decimals.");
        if (!mode.IsMoney()) throw new BusinessException("Choose how the money was paid: cash, UPI, card, bank or online.");
    }

    // ---- spending at the till (called inside the billing transaction, which holds the billing lock) -------------------

    /// <summary>Takes stored value for a bill. Returns the code of the gift card used, if any.</summary>
    public static async Task<string?> SpendAsync(AppDbContext db, DateOnly today, PaymentMode mode, int? customerId, decimal amount, string? reference, int invoiceId, string invoiceNumber)
    {
        if (mode == PaymentMode.Wallet)
        {
            if (customerId is not int customer) throw new BusinessException("Choose a customer to pay from their wallet.");
            var balance = await WalletBalanceAsync(db, customer);
            if (amount > balance) throw new BusinessException($"The wallet holds only {balance:0.00}.");
            db.WalletEntries.Add(new WalletEntry { CustomerId = customer, Amount = -amount, Kind = WalletKind.Spent, InvoiceId = invoiceId, Note = $"Paid {invoiceNumber}" });
            return null;
        }
        var key = NormaliseCode(reference);
        if (key.Length == 0) throw new BusinessException("Enter the gift card code.");
        var card = await db.GiftCards.AsNoTracking().SingleOrDefaultAsync(g => g.Code == key) ?? throw new BusinessException("No gift card with that code.");
        var status = StatusOf(card, today);
        if (status != "Active") throw new BusinessException($"Gift card {Pretty(card.Code)} is {status.ToLowerInvariant()}.");
        if (amount > card.Balance) throw new BusinessException($"Gift card {Pretty(card.Code)} holds only {card.Balance:0.00}.");
        // Conditional update: two tills can never spend the same rupee twice.
        var done = await db.GiftCards.Where(g => g.Id == card.Id && g.Balance >= amount).ExecuteUpdateAsync(u => u.SetProperty(g => g.Balance, g => g.Balance - amount));
        if (done == 0) throw new BusinessException($"Gift card {Pretty(card.Code)} no longer has enough balance.");
        db.GiftCardEntries.Add(new GiftCardEntry { GiftCardId = card.Id, Amount = -amount, Kind = GiftCardKind.Redeemed, InvoiceId = invoiceId, Note = $"Paid {invoiceNumber}" });
        return card.Code;
    }

    /// <summary>Gives stored value back when a payment made with it is reversed. Gift card money goes back to the same card.</summary>
    public static async Task GiveBackAsync(AppDbContext db, PaymentMode mode, int? customerId, decimal amount, string? reference, int invoiceId, string note)
    {
        if (amount <= 0) return;
        if (mode == PaymentMode.Wallet)
        {
            if (customerId is not int customer) throw new BusinessException("This bill has no customer to credit the wallet.");
            db.WalletEntries.Add(new WalletEntry { CustomerId = customer, Amount = amount, Kind = WalletKind.Refund, InvoiceId = invoiceId, Note = note });
            return;
        }
        var key = NormaliseCode(reference);
        var card = await db.GiftCards.SingleOrDefaultAsync(g => g.Code == key) ?? throw new BusinessException("The gift card used on this bill cannot be found.");
        card.Balance = Math.Min(card.InitialValue, card.Balance + amount);
        db.GiftCardEntries.Add(new GiftCardEntry { GiftCardId = card.Id, Amount = amount, Kind = GiftCardKind.Restored, InvoiceId = invoiceId, Note = note });
    }

    private static string? Cut(string? text, int length) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= length ? text.Trim() : text.Trim()[..length];
}
