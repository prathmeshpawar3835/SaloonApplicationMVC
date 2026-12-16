using SalonMitra.Domain.Enums;

namespace SalonMitra.Application.BusinessLogic;

public record PayInput(SalaryKind Kind, decimal Rate, int DaysInMonth, decimal DaysPresent, decimal PaidLeaveDays,
    decimal UnpaidLeaveDays, decimal HoursWorked, decimal OvertimeHours, decimal OvertimeRate, decimal Allowance,
    decimal Commission, decimal Incentive, decimal Bonus, decimal OtherDeduction, decimal AdvanceOutstanding, decimal OffDays = 0);

public record PayResult(decimal Basic, decimal LeaveDeduction, decimal Overtime, decimal AdvanceRecovery, decimal Net);

/// <summary>
/// Monthly: full salary less unpaid leave at salary / days in month. Daily: rate for days present plus
/// paid leave. Hourly: rate for hours worked.
/// Attendance: monthly salary in proportion to days present, paid leave, weekly offs and holidays. Advances are recovered up to what is payable.
/// </summary>
public static class PayrollCalculator
{
    public static PayResult Calculate(PayInput i)
    {
        var basic = BillingCalculator.Round(i.Kind switch
        {
            SalaryKind.Monthly => i.Rate,
            SalaryKind.Daily => i.Rate * (i.DaysPresent + i.PaidLeaveDays),
            SalaryKind.Hourly => i.Rate * i.HoursWorked,
            // Monthly pay for the days covered: worked, paid leave, and the days off that go with them.
            _ => i.DaysInMonth == 0 || i.DaysPresent + i.PaidLeaveDays == 0 ? 0 : i.Rate * Math.Min(i.DaysInMonth, i.DaysPresent + i.PaidLeaveDays + i.OffDays) / i.DaysInMonth
        });
        var leave = i.Kind == SalaryKind.Monthly ? Math.Min(basic, BillingCalculator.Round(i.Rate / i.DaysInMonth * i.UnpaidLeaveDays)) : 0;
        var overtime = BillingCalculator.Round(i.OvertimeHours * i.OvertimeRate);
        var payable = Math.Max(0, basic - leave + overtime + i.Allowance + i.Commission + i.Incentive + i.Bonus - i.OtherDeduction);
        var recovery = Math.Min(payable, Math.Max(0, i.AdvanceOutstanding));
        return new(basic, leave, overtime, recovery, payable - recovery);
    }

    /// <summary>Calendar days in the range, not counting the weekly off and holidays.</summary>
    public static int WorkingDays(DateOnly from, DateOnly to, DayOfWeek? weeklyOff, IReadOnlySet<DateOnly> holidays)
    {
        var count = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
            if (d.DayOfWeek != weeklyOff && !holidays.Contains(d)) count++;
        return count;
    }
}
