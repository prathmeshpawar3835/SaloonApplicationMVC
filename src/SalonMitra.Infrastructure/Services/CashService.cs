using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record CashPosition(CashDay? Day, decimal Sales, decimal Expenses, decimal Suppliers, decimal Salaries, decimal Other)
{
    public decimal Expected => (Day?.Opening ?? 0) + Sales - Expenses - Suppliers - Salaries + Other;
}

public class CashService(AppDbContext db, SalonClock clock)
{
    public async Task<CashPosition> PositionAsync(int branchId, DateOnly date)
    {
        var from = clock.ToUtc(date.ToDateTime(TimeOnly.MinValue));
        var to = from.AddDays(1);
        var day = await db.CashDays.AsNoTracking().SingleOrDefaultAsync(c => c.BranchId == branchId && c.Date == date);
        // Refunds are negative payments, so they net off here.
        var sales = await db.Payments.Where(p => p.Mode == PaymentMode.Cash && p.CreatedDate >= from && p.CreatedDate < to
            && db.Invoices.Any(i => i.Id == p.InvoiceId && i.BranchId == branchId)).SumAsync(p => p.Amount);
        // Cash taken for gift cards and wallet top-ups is in the till too, even though it is not revenue yet.
        sales += await db.GiftCards.Where(c => c.BranchId == branchId && c.SoldMode == PaymentMode.Cash && c.CreatedDate >= from && c.CreatedDate < to).SumAsync(c => (decimal?)c.InitialValue) ?? 0;
        sales += await db.WalletEntries.Where(w => w.BranchId == branchId && w.Kind == WalletKind.TopUp && w.Mode == PaymentMode.Cash && w.CreatedDate >= from && w.CreatedDate < to).SumAsync(w => (decimal?)w.Amount) ?? 0;
        var expenses = await db.Expenses.Where(e => e.BranchId == branchId && e.Date == date && e.Mode == PaymentMode.Cash && e.Status == ExpenseStatus.Approved).SumAsync(e => e.Amount);
        var suppliers = await db.SupplierPayments.Where(p => p.Mode == PaymentMode.Cash && p.CreatedDate >= from && p.CreatedDate < to
            && db.Purchases.Any(x => x.Id == p.PurchaseId && x.BranchId == branchId)).SumAsync(p => p.Amount);
        var salaries = await db.Payslips.Where(p => p.BranchId == branchId && p.PaidOn == date && p.PaidMode == PaymentMode.Cash).SumAsync(p => p.Net);
        var other = await db.CashEntries.Where(c => c.BranchId == branchId && c.Date == date).SumAsync(c => c.Amount);
        return new(day, sales, expenses, suppliers, salaries, other);
    }

    public async Task OpenAsync(int branchId, decimal opening)
    {
        if (opening < 0 || !await db.Branches.AnyAsync(b => b.Id == branchId)) throw new BusinessException("Enter the opening cash.");
        if (await db.CashDays.AnyAsync(c => c.BranchId == branchId && c.Date == clock.Today)) throw new BusinessException("Today's register is already open.");
        db.CashDays.Add(new CashDay { BranchId = branchId, Date = clock.Today, Opening = opening });
        await db.SaveChangesAsync();
    }

    public async Task EntryAsync(int branchId, decimal amount, string reason)
    {
        if (amount == 0 || string.IsNullOrWhiteSpace(reason)) throw new BusinessException("Enter an amount and a reason.");
        await OpenDayAsync(branchId);
        db.CashEntries.Add(new CashEntry { BranchId = branchId, Date = clock.Today, Amount = amount, Reason = reason.Trim() });
        db.Audit("Cash entry", $"{amount:0.00} {reason}");
        await db.SaveChangesAsync();
    }

    public async Task CloseAsync(int branchId, decimal counted, string? note)
    {
        var day = await OpenDayAsync(branchId);
        if (counted < 0) throw new BusinessException("Enter the cash you counted.");
        var position = await PositionAsync(branchId, clock.Today);
        (day.Expected, day.Counted, day.Note) = (position.Expected, counted, note?.Trim());
        db.Audit("Cash register closed", $"Expected {position.Expected:0.00}, counted {counted:0.00}");
        await db.SaveChangesAsync();
    }

    private async Task<CashDay> OpenDayAsync(int branchId)
    {
        var day = await db.CashDays.SingleOrDefaultAsync(c => c.BranchId == branchId && c.Date == clock.Today)
            ?? throw new BusinessException("Open today's register first.");
        return day.Counted is null ? day : throw new BusinessException("Today's register is closed.");
    }
}
