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

    private async Task<string> StaffWithAsync(HttpClient owner, int branchId, params string[] permissions)
    {
        var email = $"perm-{Guid.NewGuid():N}@salon.test";
        var token = await AppFixture.TokenAsync(owner, "/Owner/Staff");
        var fields = new List<(string, string)> { ("__RequestVerificationToken", token), ("FullName", "Perm Person"), ("Email", email), ("Password", app.Password), ("Designation", "Desk"), ("BranchId", branchId.ToString()) };
        fields.AddRange(permissions.Select(p => ("Permissions", p)));
        Assert.Equal(HttpStatusCode.Redirect, (await owner.PostAsync("/Owner/Staff/Create", AppFixture.Form(fields.ToArray()))).StatusCode);
        return email;
    }

    [Fact]
    public async Task A_manual_discount_needs_its_own_permission_and_a_refund_is_denied_without_one()
    {
        var (_, branchId, ownerEmail) = await NewSalonAsync();
        var owner = await app.SignInAsync(ownerEmail, "Owner");
        var plain = await app.SignInAsync(await StaffWithAsync(owner, branchId, "billing"), "Employee");
        var allowed = await app.SignInAsync(await StaffWithAsync(owner, branchId, "billing", "discount", "refund"), "Employee");
        const string phrase = "permission to give a discount";
        async Task<string> PreviewAsync(HttpClient who, string discount)
        {
            var token = await AppFixture.TokenAsync(who, "/Billing");
            return await (await who.PostAsync("/Billing/Preview", AppFixture.Form(("__RequestVerificationToken", token), ("BranchId", branchId.ToString()), ("InvoiceDiscount", discount)))).Content.ReadAsStringAsync();
        }
        Assert.Contains(phrase, await PreviewAsync(plain, "50"));
        Assert.DoesNotContain(phrase, await PreviewAsync(plain, "0"));
        Assert.DoesNotContain(phrase, await PreviewAsync(allowed, "50"));
        Assert.DoesNotContain(phrase, await PreviewAsync(owner, "50"));

        async Task<string> RefundAsync(HttpClient who)
        {
            var token = await AppFixture.TokenAsync(who, "/Billing");
            return (await who.PostAsync("/Billing/Refund", AppFixture.Form(("__RequestVerificationToken", token), ("id", "999999"), ("mode", "Cash")))).Headers.Location?.ToString() ?? "";
        }
        Assert.Contains("Denied", await RefundAsync(plain));
        Assert.DoesNotContain("Denied", await RefundAsync(allowed));
    }

    private async Task<(int Employee, string UserId)> EmployeeOfAsync(int tenant, string email)
    {
        await using var db = app.Db(new FakeTenant(tenant));
        var user = await db.Users.SingleAsync(u => u.Email == email);
        return ((await db.Employees.SingleAsync(e => e.UserId == user.Id)).Id, user.Id);
    }

    private async Task<string[]> ClaimsOfAsync(int tenant, string userId)
    {
        await using var db = app.Db(new FakeTenant(tenant));
        return await db.UserClaims.Where(c => c.UserId == userId && c.ClaimType == "perm").Select(c => c.ClaimValue!).OrderBy(x => x).ToArrayAsync();
    }

    [Fact]
    public async Task The_permission_screen_changes_what_staff_can_open_and_cannot_be_used_across_salons_or_by_staff()
    {
        var (tenantA, branchA, ownerA) = await NewSalonAsync();
        var (tenantB, _, ownerB) = await NewSalonAsync();
        var owner = await app.SignInAsync(ownerA, "Owner");
        var staffEmail = await StaffWithAsync(owner, branchA, "appointments");
        var (employee, userId) = await EmployeeOfAsync(tenantA, staffEmail);
        async Task<HttpResponseMessage> SaveAsync(HttpClient who, int id, params string[] permissions)
        {
            var token = await AppFixture.TokenAsync(who, "/Owner/Permissions");
            return await who.PostAsync("/Owner/Permissions/Save", AppFixture.Form(new[] { ("__RequestVerificationToken", token), ("id", id.ToString()) }.Concat(permissions.Select(p => ("permissions", p))).ToArray()));
        }

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/Owner/Permissions?id={employee}")).StatusCode);

        // Before: no stock screens. After granting inventory: open. After clearing everything: closed again.
        var staff = await app.SignInAsync(staffEmail, "Employee");
        Assert.Contains("Denied", (await staff.GetAsync("/Owner/Products")).Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Redirect, (await SaveAsync(owner, employee, "appointments", "inventory")).StatusCode);
        staff = await app.SignInAsync(staffEmail, "Employee");
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync("/Owner/Products")).StatusCode);
        // The saved change signed the old session out.
        await SaveAsync(owner, employee);
        Assert.NotEqual(HttpStatusCode.OK, (await staff.GetAsync("/Owner/Products")).StatusCode);
        Assert.Empty(await ClaimsOfAsync(tenantA, userId));

        // An action carries its module with it.
        await SaveAsync(owner, employee, "refund", "not-a-permission");
        Assert.Equal(new[] { "billing", "refund" }, await ClaimsOfAsync(tenantA, userId));

        // Staff cannot open or post to the screen.
        staff = await app.SignInAsync(staffEmail, "Employee");
        Assert.Contains("Denied", (await staff.GetAsync("/Owner/Permissions")).Headers.Location!.ToString());

        // Another salon's owner cannot change this person.
        var other = await app.SignInAsync(ownerB, "Owner");
        await SaveAsync(other, employee, "appointments", "reports", "accounts");
        Assert.Equal(new[] { "billing", "refund" }, await ClaimsOfAsync(tenantA, userId));
        Assert.DoesNotContain(staffEmail, await (await other.GetAsync("/Owner/Permissions")).Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Staff_with_several_branches_can_switch_only_between_the_ones_the_owner_ticked()
    {
        var (tenantA, branchA, ownerA) = await NewSalonAsync();
        var (tenantB, _, ownerB) = await NewSalonAsync();
        int second, third;
        await using (var db = app.Db(new FakeTenant(tenantA)))
        {
            var b2 = db.Branches.Add(new Branch { Name = "Second", Address = "2 Road", OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(20, 0) }).Entity;
            var b3 = db.Branches.Add(new Branch { Name = "Third", Address = "3 Road", OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(20, 0) }).Entity;
            await db.SaveChangesAsync();
            (second, third) = (b2.Id, b3.Id);
        }
        var owner = await app.SignInAsync(ownerA, "Owner");
        var staffEmail = await StaffWithAsync(owner, branchA, "appointments");
        var (employee, userId) = await EmployeeOfAsync(tenantA, staffEmail);
        async Task<HttpResponseMessage> SaveBranchesAsync(HttpClient who, params int[] branches)
        {
            var token = await AppFixture.TokenAsync(who, "/Owner/Permissions");
            return await who.PostAsync("/Owner/Permissions/Save", AppFixture.Form(new[] { ("__RequestVerificationToken", token), ("id", employee.ToString()), ("permissions", "appointments") }.Concat(branches.Select(b => ("branches", b.ToString()))).ToArray()));
        }
        async Task<int?> BranchOfAsync() { await using var db = app.Db(new FakeTenant(null)); return (await db.Users.SingleAsync(u => u.Id == userId)).BranchId; }

        // One ticked branch is not enough to switch.
        await SaveBranchesAsync(owner, branchA);
        await using (var db = app.Db(new FakeTenant(tenantA))) Assert.Empty(await db.StaffBranches.Where(x => x.UserId == userId).ToListAsync());

        Assert.Equal(HttpStatusCode.Redirect, (await SaveBranchesAsync(owner, branchA, second)).StatusCode);
        var staff = await app.SignInAsync(staffEmail, "Employee");
        var page = await (await staff.GetAsync("/Appointments")).Content.ReadAsStringAsync();
        Assert.Contains("branch-switch", page);
        Assert.Contains("Second", page);
        Assert.DoesNotContain("Third", page);

        async Task<HttpResponseMessage> SwitchAsync(int branch)
        {
            var token = await AppFixture.TokenAsync(staff, "/Appointments");
            return await staff.PostAsync("/Account/SwitchBranch", AppFixture.Form(("__RequestVerificationToken", token), ("branchId", branch.ToString()), ("returnUrl", "/Appointments")));
        }
        await SwitchAsync(third); // not ticked: refused
        Assert.Equal(branchA, await BranchOfAsync());
        await SwitchAsync(second);
        Assert.Equal(second, await BranchOfAsync());
        var after = await (await staff.GetAsync("/Appointments")).Content.ReadAsStringAsync();
        Assert.Matches("value=\"" + second + "\" selected", after);

        // Another salon's owner cannot give this person branches.
        var other = await app.SignInAsync(ownerB, "Owner");
        await SaveBranchesAsync(other, branchA, third);
        await using (var db = app.Db(new FakeTenant(tenantA))) Assert.Equal(new[] { branchA, second }.Order(), (await db.StaffBranches.Where(x => x.UserId == userId).Select(x => x.BranchId).ToListAsync()).Order());
    }
}
