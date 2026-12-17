using SalonMitra.Application.BusinessLogic;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record BookingRequest(int BranchId, int CustomerId, int EmployeeId, DateTime StartLocal, IReadOnlyList<int> ServiceIds,
    string? Notes, bool Online = false, bool WalkIn = false, bool NotifySalon = false);
public record Slot(TimeOnly Time, int EmployeeId);

public class AppointmentService(AppDbContext db, SalonClock clock)
{
    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> Next = new()
    {
        [AppointmentStatus.Pending] = [AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        [AppointmentStatus.Confirmed] = [AppointmentStatus.CheckedIn, AppointmentStatus.InProgress, AppointmentStatus.Cancelled, AppointmentStatus.NoShow],
        [AppointmentStatus.CheckedIn] = [AppointmentStatus.Waiting, AppointmentStatus.InProgress, AppointmentStatus.Cancelled],
        [AppointmentStatus.Waiting] = [AppointmentStatus.InProgress, AppointmentStatus.Cancelled],
        [AppointmentStatus.InProgress] = [AppointmentStatus.Completed],
    };

    public static IReadOnlyList<AppointmentStatus> NextStatuses(AppointmentStatus status) => Next.GetValueOrDefault(status) ?? [];

    public const int MaxUpcomingOnline = 3;

    public async Task<Appointment> BookAsync(BookingRequest request, CancellationToken ct = default)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, ct)) throw new BusinessException("Choose a customer.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync($"appointment-limit:{db.CurrentTenantId}", ct);
        await db.LockAsync($"staff:{request.EmployeeId}", ct);
        var checkedTime = await CheckAsync(request.BranchId, request.EmployeeId, request.StartLocal, request.ServiceIds, ct);
        await EnsureMonthlyLimitAsync(ct);
        if (request.Online)
        {
            var now = clock.UtcNow;
            var upcoming = await db.Appointments.IgnoreQueryFilters().CountAsync(a => a.TenantId == db.CurrentTenantId
                && a.CustomerId == request.CustomerId && a.BookedOnline && a.StartUtc > now
                && (a.Status == AppointmentStatus.Confirmed || a.Status == AppointmentStatus.Pending), ct);
            if (upcoming >= MaxUpcomingOnline)
                throw new BusinessException($"You can hold {MaxUpcomingOnline} upcoming online bookings. Call the salon for more.");
        }
        await EnsureFreeAsync(request.EmployeeId, checkedTime.Start, checkedTime.End, ct: ct);

        var appointment = new Appointment
        {
            BranchId = request.BranchId, CustomerId = request.CustomerId, EmployeeId = request.EmployeeId,
            StartUtc = checkedTime.Start, EndUtc = checkedTime.End,
            Status = request.WalkIn ? AppointmentStatus.Waiting : AppointmentStatus.Confirmed, Notes = request.Notes?.Trim(),
            BookedOnline = request.Online, IsWalkIn = request.WalkIn,
            Items = checkedTime.ServiceIds.Select(id => new AppointmentItem { ServiceId = id }).ToList()
        };
        db.Appointments.Add(appointment);
        await db.ToStaffAsync(request.EmployeeId, "Booking", $"New appointment on {request.StartLocal:dd MMM, hh:mm tt}", "/Employee/Dashboard");
        if (request.NotifySalon)
        {
            var customerName = await db.Customers.Where(c => c.Id == request.CustomerId).Select(c => c.FullName).SingleAsync(ct);
            db.Notifications.Add(new Notification
            {
                Kind = "Booking",
                Title = $"Online booking: {customerName}, {request.StartLocal.ToString(Prefs.DayMonth)} {request.StartLocal.ToString(Prefs.Time)}",
                Url = $"/Appointments?date={request.StartLocal:yyyy-MM-dd}"
            });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return appointment;
    }

    /// <summary>Puts a customer who walked in into the queue at the first free time left today.</summary>
    public async Task<Appointment> WalkInAsync(int branchId, int customerId, int? employeeId, IReadOnlyList<int> serviceIds, string? notes)
    {
        var now = TimeOnly.FromDateTime(clock.Now);
        var slot = (await SlotsAsync(branchId, clock.Today, serviceIds, employeeId)).Where(s => s.Time >= now).OrderBy(s => s.Time).FirstOrDefault()
            ?? throw new BusinessException("Nobody is free for these services for the rest of today.");
        return await BookAsync(new BookingRequest(branchId, customerId, slot.EmployeeId, clock.Today.ToDateTime(slot.Time), serviceIds, notes, WalkIn: true));
    }

    /// <summary>Moves a booking that has not started to a new time, and optionally to another person.</summary>
    public async Task<Appointment> RescheduleAsync(int appointmentId, DateTime startLocal, int? employeeId = null)
    {
        var appointment = await db.Appointments.Include(a => a.Items).SingleOrDefaultAsync(a => a.Id == appointmentId)
            ?? throw new BusinessException("Appointment not found.");
        if (appointment.Status is not (AppointmentStatus.Pending or AppointmentStatus.Confirmed))
            throw new BusinessException($"A {appointment.Status} appointment cannot be moved.");
        var staffId = employeeId ?? appointment.EmployeeId;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"staff:{staffId}");
        var checkedTime = await CheckAsync(appointment.BranchId, staffId, startLocal, appointment.Items.Select(i => i.ServiceId).ToList());
        await EnsureFreeAsync(staffId, checkedTime.Start, checkedTime.End, appointment.Id);
        (appointment.EmployeeId, appointment.StartUtc, appointment.EndUtc) = (staffId, checkedTime.Start, checkedTime.End);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return appointment;
    }

    /// <summary>Start times, every quarter hour, at which somebody can do all the chosen services.</summary>
    public async Task<IReadOnlyList<Slot>> SlotsAsync(int branchId, DateOnly date, IReadOnlyList<int> serviceIds, int? employeeId = null,
        CancellationToken ct = default)
    {
        if (serviceIds.Count == 0 || date < clock.Today || date == DateOnly.MaxValue) return [];
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId && b.IsActive, ct);
        if (branch is null) return [];
        var ids = serviceIds.Distinct().ToList();
        var durations = await db.Services.Where(s => ids.Contains(s.Id) && s.IsActive).Select(s => s.DurationMinutes).ToListAsync(ct);
        if (durations.Count != ids.Count
            || await db.ServiceBranches.AnyAsync(x => x.BranchId == branchId && !x.Available && ids.Contains(x.ServiceId), ct)
            || await db.Holidays.AnyAsync(h => h.Date == date && (h.BranchId == null || h.BranchId == branch.Id), ct)) return [];
        var minutes = durations.Sum();
        var away = (await db.Leaves.Where(l => l.Status == LeaveStatus.Approved && l.From <= date && date <= l.To).Select(l => l.EmployeeId).ToListAsync(ct)).ToHashSet();
        var staff = (await db.Employees.AsNoTracking().Where(e => e.BranchId == branchId && e.IsActive && (employeeId == null || e.Id == employeeId)).OrderBy(e => e.FullName).ToListAsync(ct))
            .Where(e => e.WeeklyOff != date.DayOfWeek && !away.Contains(e.Id) && e.CanPerform(ids)).ToList();
        if (staff.Count == 0) return [];
        var staffIds = staff.Select(e => e.Id).ToArray();
        var attendance = new AttendanceService(db, clock);
        var shifts = new Dictionary<int, DayShift?>();
        foreach (var e in staff) shifts[e.Id] = await attendance.ShiftAsync(e, date, ct);
        var dayStart = clock.ToUtc(date.ToDateTime(TimeOnly.MinValue));
        var dayEnd = clock.ToUtc(date.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var busy = await db.Appointments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.TenantId == db.CurrentTenantId && staffIds.Contains(a.EmployeeId) && a.StartUtc < dayEnd && a.EndUtc > dayStart
                && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow)
            .Select(a => new { a.EmployeeId, a.StartUtc, a.EndUtc }).ToListAsync(ct);
        var busyByStaff = busy.ToLookup(a => a.EmployeeId);

        var slots = new List<Slot>();
        for (var start = date.ToDateTime(branch.OpensAt); start.AddMinutes(minutes) <= date.ToDateTime(branch.ClosesAt); start = start.AddMinutes(15))
        {
            if (start < clock.Now) continue;
            var end = start.AddMinutes(minutes);
            var from = TimeOnly.FromDateTime(start);
            var to = TimeOnly.FromDateTime(end);
            var startUtc = clock.ToUtc(start);
            var endUtc = clock.ToUtc(end);
            var free = staff.FirstOrDefault(e => (shifts[e.Id] is not { } s || from >= s.Start && to <= s.End && !s.OverlapsBreak(from, to))
                && !busyByStaff[e.Id].Any(b => b.StartUtc < endUtc && startUtc < b.EndUtc));
            if (free is not null) slots.Add(new Slot(TimeOnly.FromDateTime(start), free.Id));
        }
        return slots;
    }

    private async Task<(DateTime Start, DateTime End, List<int> ServiceIds)> CheckAsync(int branchId, int employeeId, DateTime startLocal,
        IReadOnlyList<int> serviceIds, CancellationToken ct = default)
    {
        // Every lookup goes through the tenant filter, so ids from another salon are simply not found.
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(b => b.Id == branchId && b.IsActive, ct)
            ?? throw new BusinessException("Branch not found.");
        var staff = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.Id == employeeId && e.BranchId == branch.Id && e.IsActive, ct)
            ?? throw new BusinessException("Choose a staff member who works at this branch.");
        var date = DateOnly.FromDateTime(startLocal);
        if (await db.Holidays.AnyAsync(h => h.Date == date && (h.BranchId == null || h.BranchId == branch.Id), ct)) throw new BusinessException("The salon is closed for a holiday that day.");
        if (await db.ServiceBranches.AnyAsync(x => x.BranchId == branch.Id && !x.Available && serviceIds.Contains(x.ServiceId), ct)) throw new BusinessException("One of these services is not offered at this branch.");
        if (staff.WeeklyOff == date.DayOfWeek) throw new BusinessException($"{staff.FullName} has a weekly off that day.");
        if (await db.Leaves.AnyAsync(l => l.EmployeeId == staff.Id && l.Status == LeaveStatus.Approved && l.From <= date && date <= l.To, ct))
            throw new BusinessException($"{staff.FullName} is on leave that day.");
        var ids = serviceIds.Distinct().ToList();
        var services = await db.Services.AsNoTracking().Where(s => ids.Contains(s.Id) && s.IsActive).ToListAsync(ct);
        if (ids.Count == 0 || services.Count != ids.Count) throw new BusinessException("Choose at least one available service.");

        if (!staff.CanPerform(ids)) throw new BusinessException($"{staff.FullName} does not perform one of those services.");

        var minutes = services.Sum(s => s.DurationMinutes);
        var endLocal = startLocal.AddMinutes(minutes);
        if (startLocal < clock.Now.AddMinutes(-15)) throw new BusinessException("The time is in the past.");
        if (endLocal.Date != startLocal.Date || TimeOnly.FromDateTime(startLocal) < branch.OpensAt || TimeOnly.FromDateTime(endLocal) > branch.ClosesAt)
            throw new BusinessException($"The services take {minutes} minutes and must fit within {branch.OpensAt.ToString(Prefs.Time)} to {branch.ClosesAt.ToString(Prefs.Time)}.");
        if (await new AttendanceService(db, clock).ShiftAsync(staff, date, ct) is { } shift)
        {
            var startTime = TimeOnly.FromDateTime(startLocal);
            var endTime = TimeOnly.FromDateTime(endLocal);
            if (startTime < shift.Start || endTime > shift.End)
                throw new BusinessException($"This is outside the shift of {staff.FullName}.");
            if (shift.OverlapsBreak(startTime, endTime))
                throw new BusinessException("Choose a time outside the staff member's scheduled break.");
        }
        var start = clock.ToUtc(startLocal);
        var end = clock.ToUtc(endLocal);

        return (start, end, ids);
    }

    private async Task EnsureMonthlyLimitAsync(CancellationToken ct)
    {
        var today = clock.Today;
        var limit = await db.Subscriptions.Where(s => s.TenantId == db.CurrentTenantId && s.StartsOn <= today)
            .OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id).Select(s => s.MaxAppointments).FirstOrDefaultAsync(ct);
        if (limit is null) return;
        var month = clock.ToUtc(new DateTime(today.Year, today.Month, 1));
        if (await db.Appointments.IgnoreQueryFilters().CountAsync(a => a.TenantId == db.CurrentTenantId && a.CreatedDate >= month, ct) >= limit)
            throw new BusinessException($"Your plan allows {limit} appointments a month. Upgrade the plan to book more.");
    }

    // Looks across branches too: a person cannot be in two places.
    private async Task EnsureFreeAsync(int employeeId, DateTime start, DateTime end, int exceptId = 0, CancellationToken ct = default)
    {
        if (await db.Appointments.IgnoreQueryFilters().AnyAsync(a =>
            a.TenantId == db.CurrentTenantId && a.EmployeeId == employeeId && a.Id != exceptId
            && a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.NoShow
            && a.StartUtc < end && start < a.EndUtc, ct))
            throw new BusinessException("That staff member is already booked at this time.");
    }

    /// <param name="onlyEmployeeId">Set for staff without the appointments permission: their own bookings only.</param>
    public async Task SetStatusAsync(int appointmentId, AppointmentStatus status, int? onlyEmployeeId = null)
    {
        var appointment = await db.Appointments.SingleOrDefaultAsync(a => a.Id == appointmentId && (onlyEmployeeId == null || a.EmployeeId == onlyEmployeeId))
            ?? throw new BusinessException("Appointment not found.");
        if (!NextStatuses(appointment.Status).Contains(status))
            throw new BusinessException($"A {appointment.Status} appointment cannot be changed to {status}.");
        appointment.Status = status;
        await db.SaveChangesAsync();
        // A cancellation frees a slot: tell the salon if somebody on the waitlist can take it.
        if (status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
            await new NoShowService(db, clock, new CashService(db, clock)).ChargeIfDueAsync(appointment);
        if (status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
            await new WaitlistService(db, clock, this).NotifyAsync(appointment.BranchId, DateOnly.FromDateTime(clock.ToLocal(appointment.StartUtc)));
    }
}
