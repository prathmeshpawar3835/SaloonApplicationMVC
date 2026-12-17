using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Employee.Controllers;

public record MyDay(Domain.Entities.Employee Me, IReadOnlyList<Appointment> Upcoming, Attendance? Today, decimal Commission,
    IReadOnlyList<LeaveRequest> Leaves, DayShift? Shift, string AppointmentView, int Page, bool HasNext);
public record MyMonth(Domain.Entities.Employee Me, int Year, int Month, IReadOnlyList<Attendance> Rows, DayShift? Shift);
public record MyPay(Domain.Entities.Employee Me, IReadOnlyList<Payslip> Payslips, PerformanceSummary Performance, decimal AdvanceDue);

/// <summary>Everything here is about the signed-in person only.</summary>
[Area("Employee"), Authorize(Roles = Roles.Employee)]
public class DashboardController(AppDbContext db, AppointmentService appointments, HrService hr, AttendanceService attendance,
    PerformanceService performance, SalonClock clock) : Controller
{
    private Task<Domain.Entities.Employee> MeAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return db.Employees.AsNoTracking().SingleAsync(e => e.UserId == userId);
    }

    private IActionResult Back(string message, string action = nameof(Index))
    {
        TempData["Success"] = message;
        return RedirectToAction(action);
    }

    public async Task<IActionResult> Index(string? appointmentsView, int page = 1, CancellationToken ct = default)
    {
        const int pageSize = 20;
        var me = await MeAsync();
        var today = clock.Today;
        var from = clock.ToUtc(today.ToDateTime(TimeOnly.MinValue));
        var tomorrow = clock.ToUtc(today.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var assigned = db.Appointments.AsNoTracking().Where(a => a.EmployeeId == me.Id);
        var query = appointmentsView switch
        {
            "history" => assigned.Where(a => a.StartUtc < from).OrderByDescending(a => a.StartUtc).ThenByDescending(a => a.Id),
            "today" => assigned.Where(a => a.StartUtc >= from && a.StartUtc < tomorrow && a.Status != AppointmentStatus.Cancelled)
                .OrderBy(a => a.StartUtc).ThenBy(a => a.Id),
            _ => assigned.Where(a => a.StartUtc >= from && a.Status != AppointmentStatus.Cancelled).OrderBy(a => a.StartUtc).ThenBy(a => a.Id)
        };
        var count = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, Math.Max(1, (count + pageSize - 1) / pageSize));
        var upcoming = await query.Include(a => a.Customer).Include(a => a.Items).ThenInclude(i => i.Service)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return View(new MyDay(me, upcoming, await db.Attendances.AsNoTracking().SingleOrDefaultAsync(a => a.EmployeeId == me.Id && a.Date == today),
            (await performance.ForAsync(me.Id, 1)).Months[0].Commission,
            await db.Leaves.AsNoTracking().Where(l => l.EmployeeId == me.Id).OrderByDescending(l => l.From).Take(10).ToListAsync(),
            await attendance.ShiftAsync(me, today), appointmentsView is "today" or "history" ? appointmentsView : "upcoming", page, page * pageSize < count));
    }

    public async Task<IActionResult> Attendance(int? year, int? month)
    {
        var me = await MeAsync();
        var first = new DateOnly(Math.Clamp(year ?? clock.Today.Year, 2000, 2100), month is >= 1 and <= 12 ? month.Value : clock.Today.Month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        return View(new MyMonth(me, first.Year, first.Month,
            await db.Attendances.AsNoTracking().Where(a => a.EmployeeId == me.Id && a.Date >= first && a.Date <= last).OrderByDescending(a => a.Date).ToListAsync(),
            await attendance.ShiftAsync(me, clock.Today)));
    }

    public async Task<IActionResult> Pay()
    {
        var me = await MeAsync();
        return View(new MyPay(me,
            await db.Payslips.AsNoTracking().Where(p => p.EmployeeId == me.Id && p.Status != PayslipStatus.Draft).OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).Take(24).ToListAsync(),
            await performance.ForAsync(me.Id, 6),
            await db.Advances.Where(a => a.EmployeeId == me.Id).SumAsync(a => a.Amount - a.Recovered)));
    }

    public async Task<IActionResult> Profile() => View(await MeAsync());

    [HttpPost]
    public async Task<IActionResult> Leave(LeaveType type, DateOnly from, DateOnly to, string? reason)
    {
        await hr.ApplyLeaveAsync((await MeAsync()).Id, type, from, to, reason);
        return Back("Leave request sent.");
    }

    /// <summary>A request still waiting can be withdrawn by the person who made it.</summary>
    [HttpPost]
    public async Task<IActionResult> CancelLeave(int id)
    {
        var me = await MeAsync();
        if (!await db.Leaves.AnyAsync(l => l.Id == id && l.EmployeeId == me.Id && l.Status == LeaveStatus.Pending)) return NotFound();
        await hr.DecideLeaveAsync(id, LeaveStatus.Cancelled);
        return Back("Leave request withdrawn.");
    }

    [HttpPost]
    public async Task<IActionResult> CheckIn()
    {
        await attendance.CheckInAsync((await MeAsync()).Id);
        return Back("Checked in.");
    }

    [HttpPost]
    public async Task<IActionResult> Break()
    {
        await attendance.ToggleBreakAsync((await MeAsync()).Id);
        return Back("Break updated.");
    }

    [HttpPost]
    public async Task<IActionResult> CheckOut()
    {
        await attendance.CheckOutAsync((await MeAsync()).Id);
        return Back("Checked out.");
    }

    /// <summary>Start or complete only: cancelling stays with the front desk.</summary>
    [HttpPost]
    public async Task<IActionResult> Status(int id, AppointmentStatus status)
    {
        if (status is not (AppointmentStatus.InProgress or AppointmentStatus.Completed)) return Forbid();
        await appointments.SetStatusAsync(id, status, (await MeAsync()).Id);
        return RedirectToAction(nameof(Index));
    }
}
