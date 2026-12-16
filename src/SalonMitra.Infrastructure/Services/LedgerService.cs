using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record StatementLine(DateOnly Date, string Kind, string Description, decimal Debit, decimal Credit, decimal Balance, int? InvoiceId);
public record Statement(Customer Customer, IReadOnlyList<StatementLine> Lines, decimal Dues, decimal TotalBilled, decimal TotalReceived);

/// <summary>
/// The customer account book (udhar / khata). A bill adds to what the customer owes, a payment or credit note reduces it.
/// Bills, payments and credit notes are read from the invoices; only dues carried over from an old paper book, money
/// received against them and corrections live in <see cref="CustomerLedgerEntry"/>.
/// </summary>
public class LedgerService(AppDbContext db, SalonClock clock)
{
    /// <summary>What the customer owes now. A negative figure means the salon owes the customer.</summary>
    public static async Task<decimal> DuesAsync(AppDbContext db, int customerId)
    {
        var bills = await db.Invoices.Where(i => i.CustomerId == customerId && i.Status != InvoiceStatus.Cancelled)
            .SumAsync(i => (decimal?)(i.Total - i.Credited - i.Paid)) ?? 0;
        var entries = await db.LedgerEntries.Where(e => e.CustomerId == customerId).SumAsync(e => (decimal?)(e.Debit - e.Credit)) ?? 0;
        return bills + entries;
    }

    public Task<decimal> DuesAsync(int customerId) => DuesAsync(db, customerId);

    /// <summary>Stops a bill that would leave more owing than the limit the owner set for this customer.</summary>
    public static async Task EnsureWithinLimitAsync(AppDbContext db, int customerId, decimal newlyOwed)
    {
        if (newlyOwed <= 0) return;
        var limit = await db.Customers.Where(c => c.Id == customerId).Select(c => c.CreditLimit).SingleOrDefaultAsync();
        if (limit is not decimal max) return;
        var dues = await DuesAsync(db, customerId);
        if (dues + newlyOwed > max)
            throw new BusinessException($"This would take the customer's dues to {dues + newlyOwed:0.00}, above the credit limit of {max:0.00}. Collect some money first or raise the limit.");
    }

    public async Task<Statement> StatementAsync(int customerId)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == customerId) ?? throw new BusinessException("Customer not found.");
        var raw = new List<(DateTime At, int Order, int Id, DateOnly Date, string Kind, string Text, decimal Debit, decimal Credit, int? InvoiceId)>();

        var invoices = await db.Invoices.AsNoTracking().Where(i => i.CustomerId == customerId && i.Status != InvoiceStatus.Cancelled)
            .Select(i => new { i.Id, i.Number, i.CreatedDate, i.Total }).ToListAsync();
        var ids = invoices.Select(i => i.Id).ToList();
        var numbers = invoices.ToDictionary(i => i.Id, i => i.Number);
        foreach (var i in invoices)
        {
            var at = clock.ToLocal(i.CreatedDate);
            raw.Add((at, 1, i.Id, DateOnly.FromDateTime(at), "Bill", $"Invoice {i.Number}", i.Total, 0, i.Id));
        }
        foreach (var p in await db.Payments.AsNoTracking().Where(p => ids.Contains(p.InvoiceId)).ToListAsync())
        {
            var at = clock.ToLocal(p.CreatedDate);
            var how = string.IsNullOrWhiteSpace(p.Reference) ? p.Mode.ToString() : $"{p.Mode}, {p.Reference}";
            raw.Add(p.Amount >= 0
                ? (at, 2, p.Id, DateOnly.FromDateTime(at), "Payment", $"Received ({how}) for {numbers[p.InvoiceId]}", 0m, p.Amount, p.InvoiceId)
                : (at, 2, p.Id, DateOnly.FromDateTime(at), "Money returned", $"Returned ({how}) for {numbers[p.InvoiceId]}", -p.Amount, 0m, p.InvoiceId));
        }
        foreach (var n in await db.CreditNotes.AsNoTracking().Where(n => ids.Contains(n.InvoiceId)).ToListAsync())
        {
            var at = clock.ToLocal(n.CreatedDate);
            raw.Add((at, 3, n.Id, DateOnly.FromDateTime(at), "Credit note", $"Credit note {n.Number} for {numbers[n.InvoiceId]}", 0, n.Total, n.InvoiceId));
        }
        foreach (var e in await db.LedgerEntries.AsNoTracking().Where(e => e.CustomerId == customerId).ToListAsync())
        {
            var label = e.Kind switch
            {
                LedgerKind.OpeningDue => "Brought forward from the old khata",
                LedgerKind.OpeningPayment => $"Received ({e.Mode?.ToString() ?? "cash"}) against the old khata",
                LedgerKind.Reversal => "Entry reversed",
                LedgerKind.Fee => "No-show fee",
                _ => "Adjustment"
            };
            var text = string.Join(" · ", new[] { label, e.Reference, e.Note }.Where(x => !string.IsNullOrWhiteSpace(x)));
            raw.Add((e.EntryDate.ToDateTime(TimeOnly.MinValue), 0, e.Id, e.EntryDate, e.Kind == LedgerKind.OpeningDue ? "Brought forward" : e.Kind.ToString(), text, e.Debit, e.Credit, null));
        }

        decimal balance = 0;
        var lines = raw.OrderBy(r => r.At).ThenBy(r => r.Order).ThenBy(r => r.Id).Select(r =>
        {
            balance += r.Debit - r.Credit;
            return new StatementLine(r.Date, r.Kind, r.Text, r.Debit, r.Credit, balance, r.InvoiceId);
        }).ToList();
        return new Statement(customer, lines, balance, lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
    }

    /// <summary>
    /// Takes one payment and settles the oldest dues first: the old khata balance, then bills from the oldest.
    /// Returns a plain description of where the money went.
    /// </summary>
    public async Task<IReadOnlyList<string>> ReceiveAsync(int customerId, PaymentMode mode, decimal amount, string? reference)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        if (!mode.IsMoney()) throw new BusinessException("Choose cash, UPI, card, bank or online. Use the bill screen to spend a wallet or gift card.");
        if (amount <= 0 || amount != BillingCalculator.Round(amount)) throw new BusinessException("Enter an amount greater than zero, with at most two decimals.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        db.ChangeTracker.Clear();
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == customerId) ?? throw new BusinessException("Customer not found.");

        var carried = Math.Max(0, await db.LedgerEntries.Where(e => e.CustomerId == customerId).SumAsync(e => (decimal?)(e.Debit - e.Credit)) ?? 0);
        var open = await db.Invoices.Where(i => i.CustomerId == customerId && i.Status == InvoiceStatus.Finalized && i.Total - i.Credited - i.Paid > 0)
            .OrderBy(i => i.CreatedDate).ThenBy(i => i.Id).ToListAsync();
        var owed = carried + open.Sum(i => i.Balance);
        if (owed <= 0) throw new BusinessException("This customer owes nothing.");
        if (amount > owed) throw new BusinessException($"The customer owes only {owed:0.00}. Enter that or less.");

        var told = new List<string>();
        var left = amount;
        if (carried > 0 && left > 0)
        {
            var part = Math.Min(left, carried);
            db.LedgerEntries.Add(new CustomerLedgerEntry { CustomerId = customerId, EntryDate = clock.Today, Kind = LedgerKind.OpeningPayment, Credit = part, Mode = mode, Reference = reference?.Trim() });
            told.Add($"{part:0.00} against the old khata balance");
            left -= part;
        }
        foreach (var invoice in open)
        {
            if (left <= 0) break;
            var part = Math.Min(left, invoice.Balance);
            invoice.Paid += part;
            db.Payments.Add(new Payment { InvoiceId = invoice.Id, Mode = mode, Amount = part, Reference = reference?.Trim() });
            told.Add($"{part:0.00} against {invoice.Number}");
            left -= part;
        }
        db.Audit("Payment received", $"{customer.FullName} {amount:0.00}: {string.Join("; ", told)}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return told;
    }
}
