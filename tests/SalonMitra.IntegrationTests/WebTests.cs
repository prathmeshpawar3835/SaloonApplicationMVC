using System.Net;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class WebTests(AppFixture app)
{
    private static async Task AssertPagesAsync(HttpClient client, params string[] urls)
    {
        foreach (var url in urls)
        {
            var response = await client.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}: {response.Headers.Location}");
        }
    }

    [Fact]
    public async Task Anonymous_visitors_must_sign_in_and_health_is_open()
    {
        var client = app.Browser();
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Owner/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Customers")).StatusCode);
        await AssertPagesAsync(client, "/health", "/health/live", "/health/ready", "/Account/Login", "/Security/Forgot", "/book/glow-studio", "/book/glow-studio/login");
    }

    [Fact]
    public async Task Error_page_carries_the_same_safe_support_reference_as_the_response()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Account/Status?code=404");
        request.Headers.Add("X-Correlation-ID", "support-test-17");
        using var response = await app.Browser().SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("support-test-17", response.Headers.GetValues("X-Correlation-ID").Single());
        Assert.Contains("<code>support-test-17</code>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Forms_without_the_antiforgery_token_are_rejected()
    {
        var response = await app.Browser().PostAsync("/Account/Login", AppFixture.Form(("Email", "a@b.test"), ("Password", "x")));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Every_screen_opens_for_its_own_role_only()
    {
        var admin = await app.SignInAsync(AppFixture.AdminEmail, "SuperAdmin");
        await AssertPagesAsync(admin, "/SuperAdmin/Dashboard", "/SuperAdmin/Salons", "/SuperAdmin/Salons/Create", "/SuperAdmin/Plans", "/SuperAdmin/Plans/Edit", "/SuperAdmin/Platform", "/SuperAdmin/Revenue", "/SuperAdmin/Config", "/SuperAdmin/PlatformReports", "/SuperAdmin/PlatformReports?key=growth", "/SuperAdmin/PlatformReports?key=expiry", "/SuperAdmin/SupportAccess?id=1", "/Support");
        Assert.Contains("Denied", (await admin.GetAsync("/Owner/Dashboard")).Headers.Location!.ToString());

        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        await AssertPagesAsync(owner, "/Owner/Dashboard", "/Owner/Branches", "/Owner/Services", "/Owner/Products", "/Owner/Staff",
            "/Owner/Theme", "/Owner/Suppliers", "/Owner/Purchases", "/Owner/Stock", "/Owner/Leave", "/Owner/Payroll", "/Owner/Offers", "/Owner/Accounts", "/Owner/Reports", "/Owner/Reports?key=profit", "/Owner/Marketing", "/Owner/Settings", "/Owner/Settings/Audit", "/Owner/Settings/Export", "/Owner/Attendance", "/Owner/Attendance/Month", "/Owner/Attendance/Shifts", "/Owner/Team", "/Owner/Reports?key=attendance", "/Owner/Catalogue", "/Owner/Catalogue/Labels", "/Owner/Stock/Count", "/Customers/Duplicates", "/Customers/Export", "/Owner/Marketing", "/Owner/Offers", "/Owner/Reports?key=redemptions", "/Owner/Reports?key=loyalty-history", "/Owner/Reports?key=referrals", "/Owner/Reports?key=staff-consumption", "/Owner/Reports?key=material-cost", "/Owner/Reports?key=supplier-ledger", "/Owner/Reports?key=consumption", "/Owner/Reports?key=leave", "/Owner/Reports?key=reviews", "/Owner/Reports?key=gst", "/Owner/Reports?key=refunds", "/Owner/Subscription", "/Owner/Setup", "/Notifications", "/Support", "/Security/TwoFactor", "/Appointments?view=week", "/Appointments?view=month", "/Appointments", "/Billing", "/Billing/History", "/Customers", "/Account/Password");
        Assert.Contains("Denied", (await owner.GetAsync("/SuperAdmin/Salons")).Headers.Location!.ToString());

        var staff = await app.SignInAsync("staff@glow-studio.test", "Employee");
        await AssertPagesAsync(staff, "/Employee/Dashboard");
        foreach (var url in new[] { "/Owner/Dashboard", "/Billing", "/Customers", "/Appointments" })
            Assert.Contains("Denied", (await staff.GetAsync(url)).Headers.Location!.ToString());
    }

    [Fact]
    public async Task Expired_salon_is_read_only_and_suspended_salon_is_locked_out()
    {
        // Runs on its own salon so it cannot disturb the other tests.
        await using var platform = app.Db(new FakeTenant(null));
        var admin = await app.SignInAsync(AppFixture.AdminEmail, "SuperAdmin");
        var planId = (await platform.Plans.SingleAsync(p => p.Code == "STARTER")).Id.ToString();
        var token = await AppFixture.TokenAsync(admin, "/SuperAdmin/Salons/Create");
        var created = await admin.PostAsync("/SuperAdmin/Salons/Create", AppFixture.Form(("__RequestVerificationToken", token),
            ("Name", "Expiry Salon"), ("Slug", "expiry-salon"), ("OwnerName", "Owner"), ("OwnerEmail", "owner@expiry.test"),
            ("OwnerPassword", app.Password), ("BranchName", "Main"), ("PlanId", planId), ("Trial", "false")));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        var tenant = await platform.Tenants.SingleAsync(t => t.Slug == "expiry-salon");

        var owner = await app.SignInAsync("owner@expiry.test", "Owner");
        // Starter has no inventory module and allows one branch.
        Assert.Contains("NotInPlan", (await owner.GetAsync("/Owner/Products")).Headers.Location!.ToString());
        token = await AppFixture.TokenAsync(owner, "/Owner/Branches");
        var second = AppFixture.Form(("__RequestVerificationToken", token), ("Name", "Second"), ("OpensAt", "09:00"), ("ClosesAt", "20:00"));
        await owner.PostAsync("/Owner/Branches/Save", second);
        await using var db = app.Db(new FakeTenant(tenant.Id));
        Assert.Single(await db.Branches.ToListAsync());

        var subscription = await platform.Subscriptions.SingleAsync(s => s.TenantId == tenant.Id);
        subscription.StartsOn = app.Clock.Today.AddDays(-90);
        subscription.EndsOn = app.Clock.Today.AddDays(-60);
        await platform.SaveChangesAsync();

        await AssertPagesAsync(owner, "/Owner/Dashboard", "/Customers");
        var blocked = await owner.PostAsync("/Customers/Save", AppFixture.Form(("__RequestVerificationToken", token), ("FullName", "New"), ("Mobile", "9999999999")));
        Assert.Contains("Expired", blocked.Headers.Location!.ToString());
        Assert.Empty(await db.Customers.ToListAsync());

        tenant.Status = TenantStatus.Suspended;
        await platform.SaveChangesAsync();
        Assert.Contains("Login", (await owner.GetAsync("/Owner/Dashboard")).Headers.Location!.ToString());
    }
}
