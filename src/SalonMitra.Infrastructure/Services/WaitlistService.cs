using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record WaitlistRow(WaitlistEntry Entry, IReadOnlyList<Slot> Matches, bool Expired);

/// <summary>
/// People waiting for a slot. A slot "matches" when somebody can do the service in the customer's time window; the list
/// recomputes this from real availability every time, so it never offers a time that is gone.
/// </summary>
public class WaitlistService(AppDbContext db, SalonClock clock, AppointmentService appointments)
{
    public async Task<WaitlistEntry> AddAsync(int branchId, int customerId, int serviceId, int? employeeId, DateOnly date, TimeOnly from, TimeOnly to, string? notes, bool online = false)
    {
        if (date < clock.Today) throw new BusinessException("Choose today or a later date.");
        if (to <= from) throw new BusinessException("The latest time must be after the earliest time.");
        if (!await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive)) throw new BusinessException("Choose a branch.");
        if (!await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Choose a customer.");
        if (!await db.Services.AnyAsync(s => s.Id == serviceId && s.IsActive)) throw new BusinessException("Choose a service.");
        if (employeeId is int e && !await db.Employees.AnyAsync(x => x.Id == e && x.BranchId == branchId && x.IsActive)) throw new BusinessException("That staff member is not at this branch.");
        if (await db.WaitlistEntries.AnyAsync(w => w.CustomerId == customerId && w.ServiceId == serviceId && w.BranchId == branchId && w.Date == date && w.Status == WaitlistStatus.Waiting))
            throw new BusinessException("This customer is already waiting for that service on that day.");
        var entry = new WaitlistEntry
        {
            BranchId = branchId, CustomerId = customerId, ServiceId = serviceId, EmployeeId = employeeId, Date = date, FromTime = from, ToTime = to,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()[..Math.Min(300, notes.Trim().Length)], AddedOnline = online
        };
        db.WaitlistEntries.Add(entry);
        await db.SaveChangesAsync();
        // The slot may already be free.
        await NotifyAsync(branchId, date);
        return entry;
    }

    public async Task<IReadOnlyList<Slot>> MatchesAsync(WaitlistEntry entry)
    {
        if (entry.Status != WaitlistStatus.Waiting || entry.Date < clock.Today) return [];
        var slots = await appointments.SlotsAsync(entry.BranchId, entry.Date, [entry.ServiceId], entry.EmployeeId);
        return slots.Where(s => s.Time >= entry.FromTime && s.Time < entry.ToTime && (entry.Date > clock.Today || s.Time > TimeOnly.FromDateTime(clock.Now))).ToList();
    }

    public async Task<IReadOnlyList<WaitlistRow>> ListAsync(int? branchId, bool includeDone)
    {
        var today = clock.Today;
        var query = db.WaitlistEntries.AsNoTracking().Include(w => w.Customer).Include(w => w.Service).Include(w => w.Employee).AsQueryable();
        if (branchId is int b) query = query.Where(w => w.BranchId == b);
        query = includeDone ? query.Where(w => w.Date >= today.AddDays(-7)) : query.Where(w => w.Status == WaitlistStatus.Waiting && w.Date >= today);
        var entries = await query.OrderBy(w => w.Date).ThenBy(w => w.FromTime).ThenBy(w => w.Id).Take(200).ToListAsync();
        var rows = new List<WaitlistRow>();
        foreach (var e in entries) rows.Add(new(e, await MatchesAsync(e), e.Status == WaitlistStatus.Waiting && e.Date < today));
        return rows;
    }

    /// <summary>Books the customer into one of the matching slots and takes them off the list.</summary>
    public async Task<Appointment> BookAsync(int entryId, TimeOnly time, int employeeId)
    {
        var entry = await db.WaitlistEntries.SingleOrDefaultAsync(w => w.Id == entryId) ?? throw new BusinessException("Waiting entry not found.");
        if (entry.Status != WaitlistStatus.Waiting) throw new BusinessException("This customer is no longer waiting.");
        var matches = await MatchesAsync(entry);
        if (!matches.Any(m => m.Time == time && m.EmployeeId == employeeId)) throw new BusinessException("That time has just been taken. Pick another.");
        var appointment = await appointments.BookAsync(new BookingRequest(entry.BranchId, entry.CustomerId, employeeId, entry.Date.ToDateTime(time), [entry.ServiceId], entry.Notes, entry.AddedOnline));
        entry.Status = WaitlistStatus.Booked;
        entry.AppointmentId = appointment.Id;
        db.Audit("Waitlist booked", $"Customer {entry.CustomerId} on {entry.Date:yyyy-MM-dd} {time:HH:mm}");
        await db.SaveChangesAsync();
        return appointment;
    }

    public async Task CancelAsync(int entryId)
    {
        var entry = await db.WaitlistEntries.SingleOrDefaultAsync(w => w.Id == entryId) ?? throw new BusinessException("Waiting entry not found.");
        if (entry.Status != WaitlistStatus.Waiting) throw new BusinessException("This entry is already finished.");
        entry.Status = WaitlistStatus.Cancelled;
        await db.SaveChangesAsync();
    }

    /// <summary>Tells the salon once per entry that a slot matching it is free. Called when something is cancelled and when someone joins.</summary>
    public async Task NotifyAsync(int branchId, DateOnly date)
    {
        var waiting = await db.WaitlistEntries.Include(w => w.Customer).Include(w => w.Service)
            .Where(w => w.BranchId == branchId && w.Date == date && w.Status == WaitlistStatus.Waiting && w.NotifiedUtc == null).ToListAsync();
        var told = 0;
        foreach (var entry in waiting)
        {
            var matches = await MatchesAsync(entry);
            if (matches.Count == 0) continue;
            entry.NotifiedUtc = clock.UtcNow;
            db.Notifications.Add(new Notification
            {
                Kind = "Booking", Url = "/Waitlist",
                Title = $"A slot is free for {entry.Customer?.FullName}: {entry.Service?.Name} on {date:dd MMM} at {matches[0].Time:hh:mm tt}. Offer it from the waitlist."
            });
            told++;
        }
        if (told > 0) await db.SaveChangesAsync();
    }
}
