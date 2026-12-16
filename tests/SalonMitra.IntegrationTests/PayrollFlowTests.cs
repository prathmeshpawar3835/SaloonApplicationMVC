using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class PayrollFlowTests(AppFixture app)
{
    [Fact]
    public async Task Payroll_is_generated_once_recovers_advance_and_reverses_refunded_commission()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var hr = new HrService(db, app.Clock);
        var branch = (await db.Branches.FirstAsync()).Id;
        var person = new Employee { BranchId = branch, FullName = "Payroll Person", Designation = "Stylist", CommissionPercent = 10, SalaryKind = SalaryKind.Monthly, SalaryAmount = 20000 };
        db.Add(person);
        await db.SaveChangesAsync();
        var serviceId = (await db.Services.FirstAsync(s => s.Name == "Haircut")).Id;
        var billing = new BillingService(db, app.Clock);
        var invoice = await billing.CreateAsync(new(Guid.NewGuid(), branch, (await db.Customers.FirstAsync()).Id, null,
            [new(ItemKind.Service, serviceId, 1, person.Id, 0)], 0, []));
        await hr.GiveAdvanceAsync(person.Id, 5000);

        var today = app.Clock.Today;
        Assert.True(await hr.GenerateAsync(today.Year, today.Month) > 0);
        Assert.Equal(0, await hr.GenerateAsync(today.Year, today.Month));
        var slip = await db.Payslips.AsNoTracking().SingleAsync(p => p.EmployeeId == person.Id);
        Assert.Equal((30m, 5000m, 15030m), (slip.Commission, slip.AdvanceRecovery, slip.Net));

        await hr.ApproveAsync(slip.Id);
        await Assert.ThrowsAsync<BusinessException>(() => hr.DeleteDraftAsync(slip.Id));
        await hr.PayAsync(slip.Id, PaymentMode.Cash);
        await Assert.ThrowsAsync<BusinessException>(() => hr.PayAsync(slip.Id, PaymentMode.Cash));

        // Refunding a bill whose commission was already paid takes it back from the next payslip.
        db.ChangeTracker.Clear();
        await billing.RefundAsync(invoice.Id, PaymentMode.Cash);
        var previous = today.AddMonths(-1);
        await hr.GenerateAsync(previous.Year, previous.Month);
        var next = await db.Payslips.AsNoTracking().SingleAsync(p => p.EmployeeId == person.Id && p.Month == previous.Month);
        Assert.Equal((-30m, 19970m), (next.Commission, next.Net));
    }

    [Fact]
    public async Task Approved_leave_blocks_bookings_and_respects_the_balance()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "urban-cuts")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var hr = new HrService(db, app.Clock);
        var staff = await db.Employees.AsNoTracking().FirstAsync();
        var day = app.Clock.Today.AddDays(10);
        if (day.Year != app.Clock.Today.Year) day = app.Clock.Today.AddDays(1);
        var leave = await hr.ApplyLeaveAsync(staff.Id, LeaveType.Casual, day, day, null);
        await hr.DecideLeaveAsync(leave.Id, LeaveStatus.Approved);

        var customer = (await db.Customers.FirstAsync()).Id;
        var service = (await db.Services.FirstAsync()).Id;
        await Assert.ThrowsAsync<BusinessException>(() => new AppointmentService(db, app.Clock).BookAsync(new(staff.BranchId,
            customer, staff.Id, day.ToDateTime(new TimeOnly(11, 0)), [service], null)));
        Assert.Equal(11m, await hr.BalanceAsync(staff.Id, LeaveType.Casual, day.Year));
    }
}
