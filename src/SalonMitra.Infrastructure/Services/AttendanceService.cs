using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Attendance moves one way: in, then optional breaks, then out. A lock per person stops double taps.</summary>
public class AttendanceService(AppDbContext db, SalonClock clock)
{
    /// <summary>The shift for a day: a dated assignment first, then the usual shift, then the times on the staff record.</summary>
    public async Task<DayShift?> ShiftAsync(Employee e, DateOnly date, CancellationToken ct = default)
    {
        var shift = await db.ShiftAssignments.AsNoTracking().Where(a => a.EmployeeId == e.Id && a.From <= date && a.To >= date)
            .OrderByDescending(a => a.Id).Select(a => a.Shift).FirstOrDefaultAsync(ct);
        if (shift is null && e.ShiftId is int id) shift = await db.Shifts.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id, ct);
        if (shift is not null) return new(shift.Start, shift.End, shift.BreakMinutes, shift.GraceMinutes, shift.BreakStartsAt);
        return e.ShiftStart is TimeOnly from && e.ShiftEnd is TimeOnly to ? new(from, to, 0, 0) : null;
    }

    private async Task<(Employee, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction)> BeginAsync(int employeeId)
    {
        var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"attendance:{employeeId}");
        db.ChangeTracker.Clear();
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId && e.IsActive)
            ?? throw new BusinessException("Staff member not found.");
        return (employee, tx);
    }

    private async Task EvaluateAsync(Employee e, Attendance row)
    {
        if (row.CheckOutUtc is not DateTime end) return;
        var result = AttendanceRules.Evaluate(clock.ToLocal(row.CheckInUtc), clock.ToLocal(end), row.BreakMinutes, await ShiftAsync(e, row.Date));
        (row.LateMinutes, row.EarlyMinutes, row.OvertimeMinutes) = (result.LateMinutes, result.EarlyMinutes, result.OvertimeMinutes);
    }

    private Task<Attendance?> TodayAsync(int employeeId) =>
        db.Attendances.SingleOrDefaultAsync(a => a.EmployeeId == employeeId && a.Date == clock.Today);

    public async Task CheckInAsync(int employeeId)
    {
        var (e, tx) = await BeginAsync(employeeId);
        await using var _ = tx;
        if (await TodayAsync(e.Id) is not null) throw new BusinessException("You have already checked in today.");
        db.Attendances.Add(new Attendance { BranchId = e.BranchId, EmployeeId = e.Id, Date = clock.Today, CheckInUtc = clock.UtcNow });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>Starts a break, or ends the one running.</summary>
    public async Task ToggleBreakAsync(int employeeId)
    {
        var (e, tx) = await BeginAsync(employeeId);
        await using var _ = tx;
        var row = await TodayAsync(e.Id);
        if (row is null || row.CheckOutUtc is not null) throw new BusinessException("Breaks are taken between check in and check out.");
        if (row.BreakStartUtc is DateTime since)
        {
            row.BreakMinutes += (int)(clock.UtcNow - since).TotalMinutes;
            row.BreakStartUtc = null;
        }
        else row.BreakStartUtc = clock.UtcNow;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task CheckOutAsync(int employeeId)
    {
        var (e, tx) = await BeginAsync(employeeId);
        await using var _ = tx;
        var row = await TodayAsync(e.Id);
        if (row is null || row.CheckOutUtc is not null) throw new BusinessException("Check in first; you can check out once.");
        if (row.BreakStartUtc is DateTime since) row.BreakMinutes += (int)(clock.UtcNow - since).TotalMinutes;
        (row.BreakStartUtc, row.CheckOutUtc) = (null, clock.UtcNow);
        await EvaluateAsync(e, row);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    /// <summary>A manager's entry or correction, in local time. It counts as approved.</summary>
    public async Task CorrectAsync(int employeeId, DateOnly date, TimeOnly checkIn, TimeOnly? checkOut, int breakMinutes, string? note)
    {
        if (date > clock.Today) throw new BusinessException("Attendance cannot be entered for a future day.");
        if (string.IsNullOrWhiteSpace(note)) throw new BusinessException("Say why the attendance is being changed.");
        var start = date.ToDateTime(checkIn);
        DateTime? end = checkOut is TimeOnly o ? date.ToDateTime(o) : null;
        if (end <= start) end = end.Value.AddDays(1);
        if (breakMinutes < 0 || (end is DateTime finish && breakMinutes >= (finish - start).TotalMinutes))
            throw new BusinessException("The break is longer than the time worked.");

        var (e, tx) = await BeginAsync(employeeId);
        await using var _ = tx;
        var row = await db.Attendances.SingleOrDefaultAsync(a => a.EmployeeId == e.Id && a.Date == date);
        if (row is null) db.Attendances.Add(row = new Attendance { BranchId = e.BranchId, EmployeeId = e.Id, Date = date });
        (row.CheckInUtc, row.CheckOutUtc, row.BreakStartUtc, row.BreakMinutes) = (clock.ToUtc(start), end is DateTime x ? clock.ToUtc(x) : null, null, breakMinutes);
        (row.Status, row.Note, row.LateMinutes, row.EarlyMinutes, row.OvertimeMinutes) = (AttendanceStatus.Approved, note.Trim(), 0, 0, 0);
        await EvaluateAsync(e, row);
        db.Audit("Attendance corrected", $"Staff {e.Id} on {date:yyyy-MM-dd}: {note.Trim()}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task DecideAsync(int attendanceId, AttendanceStatus status)
    {
        var row = await db.Attendances.SingleOrDefaultAsync(a => a.Id == attendanceId) ?? throw new BusinessException("Attendance not found.");
        if (!Enum.IsDefined(status)) throw new BusinessException("Unknown status.");
        row.Status = status;
        db.Audit("Attendance " + status, $"Staff {row.EmployeeId} on {row.Date:yyyy-MM-dd}");
        await db.SaveChangesAsync();
    }

    /// <summary>Alternates the chosen shifts week by week; each person starts one shift further along.</summary>
    public async Task<int> RotateAsync(IReadOnlyList<int> employeeIds, IReadOnlyList<int> shiftIds, DateOnly from, int weeks)
    {
        if (employeeIds.Count == 0 || shiftIds.Count < 2 || weeks is < 1 or > 52) throw new BusinessException("Choose staff, at least two shifts and 1 to 52 weeks.");
        var staff = await db.Employees.Where(e => employeeIds.Contains(e.Id)).ToListAsync();
        var shifts = await db.Shifts.Where(s => shiftIds.Contains(s.Id)).OrderBy(s => s.Start).Select(s => s.Id).ToListAsync();
        if (shifts.Count < 2) throw new BusinessException("Choose at least two shifts.");
        var last = from.AddDays(weeks * 7 - 1);
        var ids = staff.Select(e => e.Id).ToList();
        await db.ShiftAssignments.Where(a => ids.Contains(a.EmployeeId) && a.From >= from && a.From <= last).ExecuteDeleteAsync();
        var n = 0;
        for (var person = 0; person < staff.Count; person++)
            for (var week = 0; week < weeks; week++, n++)
                db.ShiftAssignments.Add(new ShiftAssignment
                {
                    BranchId = staff[person].BranchId, EmployeeId = staff[person].Id, ShiftId = shifts[(person + week) % shifts.Count],
                    From = from.AddDays(week * 7), To = from.AddDays(week * 7 + 6)
                });
        db.Audit("Shift rotation", $"{staff.Count} staff, {weeks} weeks from {from:yyyy-MM-dd}");
        await db.SaveChangesAsync();
        return n;
    }
}
