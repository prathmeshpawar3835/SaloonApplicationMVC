using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>
/// Deposits taken at the desk, and fees for customers who do not come. A fee is paid from the booking's deposit first,
/// then the customer's wallet, and whatever is left goes on their ledger as money owed. Every step is recorded so a waiver can undo it exactly.
/// </summary>
public class NoShowService(AppDbContext db, SalonClock clock, CashService cash)
{
    /// <summary>Takes money towards an appointment at the desk. It counts towards the bill, or is used if the customer does not come.</summary>
    public async Task TakeDepositAsync(int appointmentId, decimal amount, PaymentMode mode)
    {
        if (amount <= 0 || amount != BillingCalculator.Round(amount)) throw new BusinessException("Enter an amount greater than zero, with at most two decimals.");
        if (!mode.IsMoney()) throw new BusinessException("Take the deposit by cash, UPI, card, bank or online.");
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId) ?? throw new BusinessException("Appointment not found.");
        if (appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow or AppointmentStatus.Completed)
            throw new BusinessException("A deposit can only be taken for a booking that is still to come.");
        if (await db.Invoices.AnyAsync(i => i.AppointmentId == appointmentId && i.Status == InvoiceStatus.Finalized)) throw new BusinessException("This appointment is already billed.");
        appointment.AdvancePaid += amount;
        if (mode == PaymentMode.Cash) await cash.EntryAsync(appointment.BranchId, amount, $"Deposit for appointment {appointment.Id}");
        db.Audit("Deposit taken", $"Appointment {appointment.Id} {amount:0.00} by {mode}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>Applies the salon's fee for a no-show or late cancellation. Does nothing when fees are off or one was already charged.</summary>
    public async Task<NoShowFee?> ChargeIfDueAsync(Appointment appointment)
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == db.CurrentTenantId);
        if (salon.NoShowFee <= 0) return null;
        string reason;
        if (appointment.Status == AppointmentStatus.NoShow) reason = "No-show";
        else if (appointment.Status == AppointmentStatus.Cancelled && salon.ChargeLateCancel && appointment.StartUtc < clock.UtcNow.AddHours(salon.CancelNoticeHours)) reason = "Late cancellation";
        else return null;
        if (await db.NoShowFees.AnyAsync(f => f.AppointmentId == appointment.Id)) return null;

        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        if (await db.NoShowFees.AnyAsync(f => f.AppointmentId == appointment.Id)) return null;
        var booking = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);
        var fee = salon.NoShowFee;
        var fromDeposit = Math.Min(booking.AdvancePaid, fee);
        var depositToWallet = booking.AdvancePaid - fromDeposit; // a deposit bigger than the fee is not kept
        var wallet = Math.Max(0, await StoredValueService.WalletBalanceAsync(db, booking.CustomerId));
        var fromWallet = Math.Min(wallet, fee - fromDeposit);
        var owed = fee - fromDeposit - fromWallet;

        var record = new NoShowFee
        {
            BranchId = booking.BranchId, AppointmentId = booking.Id, CustomerId = booking.CustomerId, Reason = reason, Amount = fee,
            FromDeposit = fromDeposit, FromWallet = fromWallet, Owed = owed, DepositToWallet = depositToWallet
        };
        if (booking.AdvancePaid > 0) { booking.AdvancePaid = 0; }
        if (depositToWallet > 0)
            db.WalletEntries.Add(new WalletEntry { CustomerId = booking.CustomerId, Amount = depositToWallet, Kind = WalletKind.Refund, BranchId = booking.BranchId, Note = $"Deposit left after the {reason.ToLowerInvariant()} fee" });
        if (fromWallet > 0)
            db.WalletEntries.Add(new WalletEntry { CustomerId = booking.CustomerId, Amount = -fromWallet, Kind = WalletKind.Adjustment, BranchId = booking.BranchId, Note = $"{reason} fee" });
        if (owed > 0)
        {
            var entry = new CustomerLedgerEntry { CustomerId = booking.CustomerId, EntryDate = clock.Today, Kind = LedgerKind.Fee, Debit = owed, Note = $"{reason} fee, appointment {booking.Id}" };
            db.LedgerEntries.Add(entry);
            await db.SaveChangesAsync();
            record.LedgerEntryId = entry.Id;
        }
        db.NoShowFees.Add(record);
        db.Audit("No-show fee", $"Appointment {booking.Id} {reason} {fee:0.00}: deposit {fromDeposit:0.00}, wallet {fromWallet:0.00}, owed {owed:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return record;
    }

    /// <summary>Cancels a fee and puts back exactly what it took: the deposit and wallet money go to the wallet, and the debt on the ledger is reversed.</summary>
    public async Task WaiveAsync(int feeId, string? note)
    {
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"billing:{tenantId}");
        var fee = await db.NoShowFees.SingleOrDefaultAsync(f => f.Id == feeId) ?? throw new BusinessException("Fee not found.");
        if (fee.Status == NoShowFeeStatus.Waived) throw new BusinessException("This fee is already waived.");
        var back = fee.FromDeposit + fee.FromWallet;
        if (back > 0)
            db.WalletEntries.Add(new WalletEntry { CustomerId = fee.CustomerId, Amount = back, Kind = WalletKind.Refund, BranchId = fee.BranchId, Note = "Fee waived" });
        if (fee.LedgerEntryId is int entryId && fee.Owed > 0)
            db.LedgerEntries.Add(new CustomerLedgerEntry { CustomerId = fee.CustomerId, EntryDate = clock.Today, Kind = LedgerKind.Reversal, Credit = fee.Owed, ReversesEntryId = entryId, Note = "Fee waived" });
        fee.Status = NoShowFeeStatus.Waived;
        fee.WaivedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(200, note.Trim().Length)];
        db.Audit("No-show fee waived", $"Appointment {fee.AppointmentId} {fee.Amount:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
