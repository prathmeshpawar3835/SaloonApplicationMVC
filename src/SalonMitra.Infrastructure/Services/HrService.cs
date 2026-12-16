using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public class HrService(AppDbContext db, SalonClock clock)
{
    private int TenantId => db.CurrentTenantId ?? throw new UnauthorizedAccessException();

    private async Task<HashSet<DateOnly>> HolidaysAsync(DateOnly from, DateOnly to, int branchId) =>
        (await db.Holidays.Where(h => h.Date >= from && h.Date <= to && (h.BranchId == null || h.BranchId == branchId)).Select(h => h.Date).ToListAsync()).ToHashSet();

    public async Task<LeaveRequest> ApplyLeaveAsync(int employeeId, LeaveType type, DateOnly from, DateOnly to, string? reason)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId && e.IsActive)
            ?? throw new BusinessException("Staff member not found.");
        if (to < from || to.DayNumber - from.DayNumber > 60 || from.Year != to.Year || !Enum.IsDefined(type))
            throw new BusinessException("Choose a date range of up to 60 days within one year.");
        var days = PayrollCalculator.WorkingDays(from, to, employee.WeeklyOff, await HolidaysAsync(from, to, employee.BranchId));
        if (days == 0) throw new BusinessException("Those days are already off.");
        if (await db.Leaves.AnyAsync(l => l.EmployeeId == employeeId && (l.Status == LeaveStatus.Pending || l.Status == LeaveStatus.Approved) && l.From <= to && from <= l.To))
            throw new BusinessException("There is already leave for some of these days.");
        var leave = new LeaveRequest { BranchId = employee.BranchId, EmployeeId = employeeId, Type = type, From = from, To = to, Days = days, Reason = reason?.Trim() };
        db.Leaves.Add(leave);
        if (await db.Tenants.AnyAsync(t => t.Id == db.CurrentTenantId && t.NotifyLeave))
            db.Notifications.Add(new Notification { Kind = "Leave", Title = $"{employee.FullName} asked for leave from {from.ToString(Prefs.DayMonth)}", Url = "/Owner/Leave" });
        await db.SaveChangesAsync();
        return leave;
    }

    /// <summary>Days left this year, or null where the type is not limited.</summary>
    public async Task<decimal?> BalanceAsync(int employeeId, LeaveType type, int year)
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId);
        decimal? allowed = type switch { LeaveType.Casual => salon.CasualLeaveDays, LeaveType.Sick => salon.SickLeaveDays, LeaveType.Paid => salon.PaidLeaveDays, _ => null };
        if (allowed is null) return null;
        var (first, last) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        var used = await db.Leaves.Where(l => l.EmployeeId == employeeId && l.Type == type && l.Status == LeaveStatus.Approved && l.From >= first && l.From <= last)
            .SumAsync(l => l.Days);
        return allowed - used;
    }

    public async Task DecideLeaveAsync(int leaveId, LeaveStatus decision)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"leave:{TenantId}");
        db.ChangeTracker.Clear();
        var leave = await db.Leaves.SingleOrDefaultAsync(l => l.Id == leaveId) ?? throw new BusinessException("Leave request not found.");
        var allowed = (leave.Status, decision) is (LeaveStatus.Pending, LeaveStatus.Approved or LeaveStatus.Rejected or LeaveStatus.Cancelled)
            or (LeaveStatus.Approved, LeaveStatus.Cancelled);
        if (!allowed) throw new BusinessException($"A {leave.Status} request cannot be changed to {decision}.");
        if (decision == LeaveStatus.Approved && await BalanceAsync(leave.EmployeeId, leave.Type, leave.From.Year) is decimal left && left < leave.Days)
            throw new BusinessException($"Only {left:0.#} days of {leave.Type} leave are left.");
        leave.Status = decision;
        await db.ToStaffAsync(leave.EmployeeId, "Leave", $"Your leave from {leave.From.ToString(Prefs.DayMonth)} was {decision.ToString().ToLower()}.", "/Employee/Dashboard/Attendance");
        db.Audit("Leave " + decision, $"Request {leave.Id}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task GiveAdvanceAsync(int employeeId, decimal amount)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == employeeId) ?? throw new BusinessException("Staff member not found.");
        if (amount <= 0) throw new BusinessException("Enter the advance amount.");
        db.Advances.Add(new SalaryAdvance { BranchId = employee.BranchId, EmployeeId = employeeId, Date = clock.Today, Amount = amount });
        db.Audit("Salary advance", $"Staff {employeeId}: {amount:0.00}");
        await db.SaveChangesAsync();
    }

    /// <summary>Creates a draft for every active staff member who does not have a payslip for the month.</summary>
    public async Task<int> GenerateAsync(int year, int month)
    {
        var today = clock.Today;
        if (month is < 1 or > 12 || year < 2000 || new DateOnly(year, month, 1) > today) throw new BusinessException("Choose this month or an earlier one.");
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var endUtc = clock.ToUtc(last.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var startUtc = clock.ToUtc(first.ToDateTime(TimeOnly.MinValue));

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"payroll:{TenantId}");
        await db.LockAsync($"billing:{TenantId}"); // no refunds while commission is being claimed
        db.ChangeTracker.Clear();
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == TenantId);
        var done = await db.Payslips.Where(p => p.Year == year && p.Month == month).Select(p => p.EmployeeId).ToListAsync();
        var employees = await db.Employees.Where(e => e.IsActive && !done.Contains(e.Id)).ToListAsync();
        var slabs = await db.CommissionSlabs.AsNoTracking().ToListAsync();

        foreach (var e in employees)
        {
            var holidays = await HolidaysAsync(first, last, e.BranchId);
            var attendance = await db.Attendances.Where(a => a.EmployeeId == e.Id && a.Date >= first && a.Date <= last && a.Status != AttendanceStatus.Rejected).ToListAsync();
            var hours = attendance.Where(a => a.CheckOutUtc != null).Select(a => (decimal)(a.CheckOutUtc!.Value - a.CheckInUtc).TotalHours - a.BreakMinutes / 60m).ToList();
            var off = last.Day - PayrollCalculator.WorkingDays(first, last, e.WeeklyOff, holidays);
            var leaves = await db.Leaves.Where(l => l.EmployeeId == e.Id && l.Status == LeaveStatus.Approved && l.From <= last && l.To >= first).ToListAsync();
            decimal LeaveDays(Func<LeaveRequest, bool> match) => leaves.Where(match).Sum(l =>
                PayrollCalculator.WorkingDays(l.From > first ? l.From : first, l.To < last ? l.To : last, e.WeeklyOff, holidays));

            // Commission not yet paid, less commission already paid on bills refunded since.
            var earned = await db.InvoiceLines.Where(l => l.EmployeeId == e.Id && l.PayslipId == null && l.Commission != 0
                && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == InvoiceStatus.Finalized && i.CreatedDate < endUtc)).ToListAsync();
            var reversed = await db.InvoiceLines.Where(l => l.EmployeeId == e.Id && l.PayslipId != null && l.ReversedPayslipId == null
                && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == InvoiceStatus.Refunded)).ToListAsync();
            var revenue = await db.InvoiceLines.Where(l => l.EmployeeId == e.Id
                && db.Invoices.Any(i => i.Id == l.InvoiceId && i.Status == InvoiceStatus.Finalized && i.CreatedDate >= startUtc && i.CreatedDate < endUtc)).SumAsync(l => l.Taxable);
            var advances = await db.Advances.Where(a => a.EmployeeId == e.Id && a.Recovered < a.Amount).ToListAsync();
            // Drafts have already claimed part of an advance.
            var claimed = await db.Payslips.Where(p => p.EmployeeId == e.Id && p.Status == PayslipStatus.Draft).SumAsync(p => p.AdvanceRecovery);

            var slip = new Payslip
            {
                BranchId = e.BranchId, EmployeeId = e.Id, Year = year, Month = month,
                DaysPresent = attendance.Count, HoursWorked = Math.Round(hours.Sum(), 2),
                PaidLeaveDays = LeaveDays(l => l.Type != LeaveType.Unpaid), UnpaidLeaveDays = LeaveDays(l => l.Type == LeaveType.Unpaid),
                Allowance = e.Allowance, Commission = earned.Sum(l => l.Commission) - reversed.Sum(l => l.Commission)
                    + SlabCommission(slabs, revenue),
                Incentive = e.MonthlyTarget > 0 && revenue >= e.MonthlyTarget ? e.TargetIncentive : 0
            };
            var result = PayrollCalculator.Calculate(new PayInput(e.SalaryKind, e.SalaryAmount, last.Day, slip.DaysPresent, slip.PaidLeaveDays,
                slip.UnpaidLeaveDays, slip.HoursWorked, Math.Round(attendance.Sum(a => a.OvertimeMinutes) / 60m, 2),
                salon.OvertimeHourlyRate, slip.Allowance, slip.Commission, slip.Incentive, 0, 0, advances.Sum(a => a.Amount - a.Recovered) - claimed, off));
            (slip.Basic, slip.LeaveDeduction, slip.Overtime, slip.AdvanceRecovery, slip.Net) =
                (result.Basic, result.LeaveDeduction, result.Overtime, result.AdvanceRecovery, result.Net);
            db.Payslips.Add(slip);
            await db.SaveChangesAsync();
            foreach (var line in earned) line.PayslipId = slip.Id;
            foreach (var line in reversed) line.ReversedPayslipId = slip.Id;
        }
        db.Audit("Salary generation", $"{year}-{month:00}: {employees.Count} payslips");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return employees.Count;
    }

    public static decimal SlabCommission(IReadOnlyList<CommissionSlab> slabs, decimal revenue)
    {
        var reached = slabs.Where(s => revenue >= s.MinRevenue).OrderByDescending(s => s.MinRevenue).FirstOrDefault();
        return reached is null ? 0 : BillingCalculator.Round(revenue * reached.Percent / 100m);
    }

    private async Task<Payslip> DraftAsync(int id)
    {
        var slip = await db.Payslips.SingleOrDefaultAsync(p => p.Id == id) ?? throw new BusinessException("Payslip not found.");
        return slip.Status == PayslipStatus.Draft ? slip : throw new BusinessException("Only a draft payslip can be changed.");
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginAsync()
    {
        var tx = await db.Database.BeginTransactionAsync();
        await db.LockAsync($"payroll:{TenantId}");
        db.ChangeTracker.Clear();
        return tx;
    }

    public async Task AdjustAsync(int payslipId, decimal bonus, decimal deduction)
    {
        if (bonus < 0 || deduction < 0) throw new BusinessException("Bonus and deduction cannot be negative.");
        await using var tx = await BeginAsync();
        var slip = await DraftAsync(payslipId);
        // Everything that can be paid before recovering the advance.
        var payable = slip.Basic - slip.LeaveDeduction + slip.Overtime + slip.Allowance + slip.Commission + slip.Incentive + bonus - deduction;
        if (payable < 0) throw new BusinessException("The deduction is more than the salary.");
        (slip.Bonus, slip.OtherDeduction) = (bonus, deduction);
        slip.AdvanceRecovery = Math.Min(slip.AdvanceRecovery, payable);
        slip.Net = payable - slip.AdvanceRecovery;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task DeleteDraftAsync(int payslipId)
    {
        await using var tx = await BeginAsync();
        var slip = await DraftAsync(payslipId);
        await db.InvoiceLines.Where(l => l.PayslipId == slip.Id).ExecuteUpdateAsync(u => u.SetProperty(l => l.PayslipId, (int?)null));
        await db.InvoiceLines.Where(l => l.ReversedPayslipId == slip.Id).ExecuteUpdateAsync(u => u.SetProperty(l => l.ReversedPayslipId, (int?)null));
        db.Payslips.Remove(slip);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task ApproveAsync(int payslipId)
    {
        await using var tx = await BeginAsync();
        var slip = await DraftAsync(payslipId);
        var remaining = slip.AdvanceRecovery;
        foreach (var advance in await db.Advances.Where(a => a.EmployeeId == slip.EmployeeId && a.Recovered < a.Amount).OrderBy(a => a.Date).ToListAsync())
        {
            var take = Math.Min(remaining, advance.Amount - advance.Recovered);
            advance.Recovered += take;
            remaining -= take;
        }
        slip.Status = PayslipStatus.Approved;
        await db.ToStaffAsync(slip.EmployeeId, "Payroll", $"Your payslip for {slip.Month}/{slip.Year} is ready.", "/Employee/Dashboard/Pay");
        db.Audit("Payroll approval", $"Payslip {slip.Id}: {slip.Net:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task PayAsync(int payslipId, PaymentMode mode)
    {
        if (!mode.IsMoney()) throw new BusinessException("Pay salaries by cash, UPI, card, bank or online.");
        await using var tx = await BeginAsync();
        var slip = await db.Payslips.SingleOrDefaultAsync(p => p.Id == payslipId);
        if (slip is null || slip.Status != PayslipStatus.Approved) throw new BusinessException("Approve the payslip first; it can be paid once.");
        (slip.Status, slip.PaidOn, slip.PaidMode) = (PayslipStatus.Paid, clock.Today, mode);
        await db.ToStaffAsync(slip.EmployeeId, "Payroll", $"Your salary for {slip.Month}/{slip.Year} was paid.", "/Employee/Dashboard/Pay");
        db.ToOwners("Payroll", $"Salary paid: {slip.Net:0.00} for {slip.Month}/{slip.Year}", "/Owner/Payroll");
        db.Audit("Salary paid", $"Payslip {slip.Id}: {slip.Net:0.00}");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
