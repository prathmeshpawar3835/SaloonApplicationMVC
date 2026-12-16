using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Enums;

namespace SalonMitra.UnitTests;

public class PayrollTests
{
    private static PayInput Input(SalaryKind kind, decimal rate) => new(kind, rate, 30, 20, 2, 3, 160, 5, 100, 500, 1000, 0, 0, 200, 0);

    [Fact]
    public void Monthly_salary_loses_unpaid_leave_and_adds_extras()
    {
        var r = PayrollCalculator.Calculate(Input(SalaryKind.Monthly, 30000));
        Assert.Equal((30000m, 3000m, 500m, 28800m), (r.Basic, r.LeaveDeduction, r.Overtime, r.Net));
    }

    [Theory]
    [InlineData(SalaryKind.Daily, 1000, 22000)]
    [InlineData(SalaryKind.Hourly, 100, 16000)]
    public void Daily_and_hourly_pay_follow_attendance(SalaryKind kind, decimal rate, decimal basic) =>
        Assert.Equal(basic, PayrollCalculator.Calculate(Input(kind, rate)).Basic);

    [Fact]
    public void Advance_recovery_never_exceeds_the_pay()
    {
        var r = PayrollCalculator.Calculate(Input(SalaryKind.Monthly, 30000) with { AdvanceOutstanding = 100000 });
        Assert.Equal((28800m, 0m), (r.AdvanceRecovery, r.Net));
    }

    [Fact]
    public void Working_days_skip_weekly_off_and_holidays() =>
        Assert.Equal(5, PayrollCalculator.WorkingDays(new(2026, 3, 1), new(2026, 3, 7), DayOfWeek.Sunday, new HashSet<DateOnly> { new(2026, 3, 4) }));
}
