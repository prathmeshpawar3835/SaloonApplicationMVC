using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record DayRow(Domain.Entities.Employee Employee, Attendance? Attendance, string Note);
public record DayScreen(DateOnly Date, IReadOnlyList<DayRow> Rows);
public record MonthRow(Domain.Entities.Employee Employee, IReadOnlyDictionary<int, string> Marks, int Present, int Late, decimal Hours, decimal Overtime);
public record MonthScreen(int Year, int Month, IReadOnlyList<MonthRow> Rows);
public record ShiftScreen(IReadOnlyList<Shift> Shifts, IReadOnlyList<ShiftAssignment> Assignments, IReadOnlyList<Domain.Entities.Employee> Staff);

[Authorize(Policy = "perm:attendance"), RequireFeature(Features.Staff)]
public class AttendanceController(AppDbContext db, AttendanceService attendance, SalonClock clock) : SalonController
{
    private Task<List<Domain.Entities.Employee>> StaffAsync() =>
        db.Employees.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync();

    public async Task<IActionResult> Index(DateOnly? date)
    {
        var day = date ?? clock.Today;
        var staff = await StaffAsync();
        var rows = await db.Attendances.AsNoTracking().Where(a => a.Date == day).ToDictionaryAsync(a => a.EmployeeId);
        var leave = await db.Leaves.AsNoTracking().Where(l => l.Status == LeaveStatus.Approved && l.From <= day && l.To >= day).Select(l => l.EmployeeId).ToListAsync();
        var closed = await db.Holidays.AsNoTracking().Where(h => h.Date == day).Select(h => h.BranchId).ToListAsync();
        return View(new DayScreen(day, staff.Select(e => new DayRow(e, rows.GetValueOrDefault(e.Id),
            leave.Contains(e.Id) ? "On leave" : closed.Any(b => b == null || b == e.BranchId) ? "Holiday" : e.WeeklyOff == day.DayOfWeek ? "Weekly off" : "Absent")).ToList()));
    }

    public async Task<IActionResult> Month(int? year, int? month)
    {
        var (y, m) = (year ?? clock.Today.Year, month is >= 1 and <= 12 ? month.Value : clock.Today.Month);
        var first = new DateOnly(Math.Clamp(y, 2000, 2100), m, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var rows = await db.Attendances.AsNoTracking().Where(a => a.Date >= first && a.Date <= last).ToListAsync();
        var leaves = await db.Leaves.AsNoTracking().Where(l => l.Status == LeaveStatus.Approved && l.From <= last && l.To >= first).ToListAsync();
        var holidays = await db.Holidays.AsNoTracking().Where(h => h.Date >= first && h.Date <= last).Select(h => new { h.Date, h.BranchId }).ToListAsync();

        var screen = (await StaffAsync()).Select(e =>
        {
            var mine = rows.Where(a => a.EmployeeId == e.Id && a.Status != AttendanceStatus.Rejected).ToDictionary(a => a.Date.Day);
            var marks = Enumerable.Range(1, last.Day).ToDictionary(d => d, d =>
            {
                var on = new DateOnly(first.Year, m, d);
                if (mine.TryGetValue(d, out var a)) return a.LateMinutes > 0 ? "L" : "P";
                if (leaves.Any(l => l.EmployeeId == e.Id && l.From <= on && l.To >= on)) return "Lv";
                if (holidays.Any(h => h.Date == on && (h.BranchId == null || h.BranchId == e.BranchId))) return "H";
                if (e.WeeklyOff == on.DayOfWeek) return "O";
                return on > clock.Today ? "" : "A";
            });
            var hours = mine.Values.Where(a => a.CheckOutUtc != null).Sum(a => (decimal)(a.CheckOutUtc!.Value - a.CheckInUtc).TotalHours - a.BreakMinutes / 60m);
            return new MonthRow(e, marks, mine.Count, mine.Values.Count(a => a.LateMinutes > 0), Math.Round(hours, 1), Math.Round(mine.Values.Sum(a => a.OvertimeMinutes) / 60m, 1));
        }).ToList();
        return View(new MonthScreen(first.Year, m, screen));
    }

    [HttpPost]
    public async Task<IActionResult> Correct(int employeeId, DateOnly date, TimeOnly checkIn, TimeOnly? checkOut, int breakMinutes, string? note)
    {
        await attendance.CorrectAsync(employeeId, date, checkIn, checkOut, breakMinutes, note);
        TempData["Success"] = "Attendance saved.";
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, AttendanceStatus status, DateOnly date)
    {
        await attendance.DecideAsync(id, status);
        TempData["Success"] = $"Attendance {status.ToString().ToLowerInvariant()}.";
        return RedirectToAction(nameof(Index), new { date = date.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> Shifts() => View(new ShiftScreen(
        await db.Shifts.AsNoTracking().OrderBy(s => s.Start).ToListAsync(),
        await db.ShiftAssignments.AsNoTracking().Include(a => a.Employee).Include(a => a.Shift).Where(a => a.To >= clock.Today).OrderBy(a => a.From).ThenBy(a => a.EmployeeId).Take(200).ToListAsync(),
        await StaffAsync()));

    [HttpPost]
    public async Task<IActionResult> SaveShift(int id, string? name, TimeOnly start, TimeOnly end, int breakMinutes, int graceMinutes, TimeOnly? breakStartsAt)
    {
        if (string.IsNullOrWhiteSpace(name) || start == end || breakMinutes is < 0 or > 480 || graceMinutes is < 0 or > 120)
            throw new BusinessException("Enter a name, different start and end times, and sensible break and grace minutes.");
        if (breakStartsAt is TimeOnly planned && (breakMinutes == 0 || planned < start
            || planned.ToTimeSpan().Add(TimeSpan.FromMinutes(breakMinutes)) > end.ToTimeSpan()))
            throw new BusinessException("Schedule the break within the shift and enter its duration.");
        var shift = id == 0 ? new Shift() : await db.Shifts.SingleOrDefaultAsync(s => s.Id == id);
        if (shift is null) return NotFound();
        (shift.Name, shift.Start, shift.End, shift.BreakMinutes, shift.GraceMinutes) = (name.Trim(), start, end, breakMinutes, graceMinutes);
        shift.BreakStartsAt = breakStartsAt;
        if (id == 0) db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        return Done("Shift saved.", nameof(Shifts));
    }

    [HttpPost]
    public async Task<IActionResult> Assign(int employeeId, int shiftId, DateOnly from, DateOnly to)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId);
        if (employee is null || !await db.Shifts.AnyAsync(s => s.Id == shiftId)) return NotFound();
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new BusinessException("Choose a sensible date range.");
        db.ShiftAssignments.Add(new ShiftAssignment { BranchId = employee.BranchId, EmployeeId = employeeId, ShiftId = shiftId, From = from, To = to });
        await db.SaveChangesAsync();
        return Done("Shift assigned.", nameof(Shifts));
    }

    [HttpPost]
    public async Task<IActionResult> Unassign(int id)
    {
        var row = await db.ShiftAssignments.SingleOrDefaultAsync(a => a.Id == id);
        if (row is null) return NotFound();
        db.ShiftAssignments.Remove(row);
        await db.SaveChangesAsync();
        return Done("Assignment removed.", nameof(Shifts));
    }

    [HttpPost]
    public async Task<IActionResult> Rotate(List<int> employeeIds, List<int> shiftIds, DateOnly from, int weeks)
    {
        var n = await attendance.RotateAsync(employeeIds, shiftIds, from, weeks);
        return Done($"{n} weekly assignments made.", nameof(Shifts));
    }
}
