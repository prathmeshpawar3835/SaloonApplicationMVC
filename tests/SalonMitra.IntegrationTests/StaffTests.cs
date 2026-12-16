using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class StaffTests(AppFixture app)
{
    private async Task<(int TenantId, int BranchId, string Email)> NewSalonAsync()
    {
        var slug = "h-" + Guid.NewGuid().ToString("N")[..10];
        var email = $"owner@{slug}.test";
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", email, app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        return (tenantId, (await db.Branches.SingleAsync()).Id, email);
    }

    [Fact]
    public async Task Commission_follows_the_closest_rule()
    {
        var (tenantId, branchId, _) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var staff = new Employee { BranchId = branchId, FullName = "Asha", Designation = "Stylist", CommissionPercent = 10 };
        var cut = new SalonService { Name = "Cut", Price = 1000, DurationMinutes = 30, GstPercent = 0 };
        var spa = new SalonService { Name = "Spa", Price = 1000, DurationMinutes = 30, GstPercent = 0 };
        db.AddRange(staff, cut, spa);
        await db.SaveChangesAsync();
        db.CommissionRules.AddRange(
            new CommissionRule { Kind = ItemKind.Service, ItemId = spa.Id, Percent = 20 },
            new CommissionRule { Kind = ItemKind.Service, ItemId = spa.Id, EmployeeId = staff.Id, Percent = 25, Amount = 5 });
        await db.SaveChangesAsync();

        var invoice = await new BillingService(db, app.Clock).CreateAsync(new BillRequest(Guid.NewGuid(), branchId, null, null,
            [new BillItem(ItemKind.Service, cut.Id, 1, staff.Id, 0), new BillItem(ItemKind.Service, spa.Id, 1, staff.Id, 0)],
            0, [new BillPayment(PaymentMode.Cash, 2000, null)]));

        Assert.Equal([100m, 255m], invoice.Lines.OrderBy(l => l.ItemId).Select(l => l.Commission));
    }

    [Fact]
    public async Task Attendance_is_entered_once_and_late_time_is_measured_against_the_shift()
    {
        var (tenantId, branchId, _) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var shift = new Shift { Name = "Day", Start = new TimeOnly(10, 0), End = new TimeOnly(19, 0), BreakMinutes = 60, GraceMinutes = 10 };
        db.Shifts.Add(shift);
        await db.SaveChangesAsync();
        var staff = new Employee { BranchId = branchId, FullName = "Ravi", Designation = "Stylist", ShiftId = shift.Id };
        db.Employees.Add(staff);
        await db.SaveChangesAsync();
        var service = new AttendanceService(db, app.Clock);

        await service.CorrectAsync(staff.Id, app.Clock.Today.AddDays(-1), new TimeOnly(10, 30), new TimeOnly(20, 0), 30, "Forgot to check in");
        var row = await db.Attendances.AsNoTracking().SingleAsync();
        Assert.Equal((30, 0, 60), (row.LateMinutes, row.EarlyMinutes, row.OvertimeMinutes));

        await service.CheckInAsync(staff.Id);
        await Assert.ThrowsAsync<BusinessException>(() => service.CheckInAsync(staff.Id));
        await service.ToggleBreakAsync(staff.Id);
        await service.CheckOutAsync(staff.Id);
        await Assert.ThrowsAsync<BusinessException>(() => service.CheckOutAsync(staff.Id));
    }

    [Theory]
    [InlineData(10, 5, 19, 0, 0, 0, 0)]    // within grace
    [InlineData(10, 30, 18, 0, 30, 60, 0)] // late and early
    [InlineData(9, 0, 19, 0, 0, 0, 120)]   // long day
    public void Day_is_judged_by_the_shift(int inHour, int inMinute, int outHour, int outMinute, int late, int early, int overtime)
    {
        var day = new DateTime(2026, 3, 2);
        var result = AttendanceRules.Evaluate(day.AddHours(inHour).AddMinutes(inMinute), day.AddHours(outHour).AddMinutes(outMinute), 0,
            new DayShift(new TimeOnly(10, 0), new TimeOnly(19, 0), 60, 10));
        Assert.Equal((late, early), (result.LateMinutes, result.EarlyMinutes));
        Assert.Equal(Math.Max(0, (outHour * 60 + outMinute) - (inHour * 60 + inMinute) - 480), result.OvertimeMinutes);
        if (overtime > 0) Assert.Equal(overtime, result.OvertimeMinutes);
    }

    [Fact]
    public async Task Staff_reach_only_what_their_permissions_allow()
    {
        var (_, branchId, email) = await NewSalonAsync();
        var owner = await app.SignInAsync(email, "Owner");
        var staffEmail = $"inv-{Guid.NewGuid():N}@salon.test";
        var token = await AppFixture.TokenAsync(owner, "/Owner/Staff");
        var created = await owner.PostAsync("/Owner/Staff/Create", AppFixture.Form(("__RequestVerificationToken", token), ("FullName", "Stock Person"),
            ("Email", staffEmail), ("Password", app.Password), ("Designation", "Store"), ("BranchId", branchId.ToString()), ("Role", "Inventory Manager")));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);

        var staff = await app.SignInAsync(staffEmail, "Employee");
        foreach (var url in new[] { "/Owner/Products", "/Owner/Suppliers", "/Employee/Dashboard", "/Employee/Dashboard/Attendance", "/Employee/Dashboard/Pay", "/Employee/Dashboard/Profile" })
            Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(url)).StatusCode);
        foreach (var url in new[] { "/Owner/Reports", "/Owner/Payroll", "/Owner/Staff", "/Owner/Accounts", "/Owner/Attendance", "/Owner/Settings" })
            Assert.Contains("Denied", (await staff.GetAsync(url)).Headers.Location!.ToString());
    }
}
