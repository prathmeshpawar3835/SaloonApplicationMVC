using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class PortalTests(AppFixture app)
{
    private const string Password = "Book-me-123";

    private HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string from, string to, params (string, string)[] fields)
    {
        var page = await client.GetStringAsync(from);
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var values = fields.Select(f => new KeyValuePair<string, string>(f.Item1, f.Item2)).ToList();
        values.Add(new("__RequestVerificationToken", token));
        return await client.PostAsync(to, new FormUrlEncodedContent(values));
    }

    [Fact]
    public async Task A_new_customer_can_register_book_and_cancel()
    {
        await using var db = app.Db(new FakeTenant(null));
        var tenant = await db.Tenants.SingleAsync(t => t.Slug == "glow-studio");
        var branch = await db.Branches.IgnoreQueryFilters().FirstAsync(b => b.TenantId == tenant.Id);
        var service = await db.Services.IgnoreQueryFilters().FirstAsync(s => s.TenantId == tenant.Id && s.IsActive);
        var client = Client();
        var day = app.Clock.Today.AddDays(9).ToString("yyyy-MM-dd");
        var query = $"/book/glow-studio?branchId={branch.Id}&serviceIds={service.Id}&date={day}";

        var register = await PostAsync(client, "/book/glow-studio/login", "/book/glow-studio/register",
            ("name", "Online Person"), ("mobile", "9000011111"), ("password", Password));
        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);

        var page = await client.GetStringAsync(query);
        var time = Regex.Match(page, "name=\"time\" value=\"(\\d\\d:\\d\\d)\"").Groups[1].Value;
        Assert.NotEmpty(time);
        var booked = await PostAsync(client, query, "/book/glow-studio/confirm",
            ("branchId", branch.Id.ToString()), ("serviceIds", service.Id.ToString()), ("date", day), ("time", time));
        Assert.Equal("/book/glow-studio/mine", booked.Headers.Location?.OriginalString);

        var customer = await db.Customers.IgnoreQueryFilters().SingleAsync(c => c.Mobile == "9000011111");
        Assert.Equal(tenant.Id, customer.TenantId);
        Assert.False(customer.PortalVerified);
        var appointment = await db.Appointments.IgnoreQueryFilters().SingleAsync(a => a.CustomerId == customer.Id);
        Assert.True(appointment.BookedOnline);

        await PostAsync(client, "/book/glow-studio/mine", "/book/glow-studio/cancel", ("id", appointment.Id.ToString()));
        await using var fresh = app.Db(new FakeTenant(null));
        Assert.Equal(Domain.Enums.AppointmentStatus.Cancelled, (await fresh.Appointments.IgnoreQueryFilters().SingleAsync(a => a.Id == appointment.Id)).Status);

        // The same account means nothing at another salon.
        var other = await client.GetAsync("/book/urban-cuts/mine");
        Assert.Contains("/book/urban-cuts/login", other.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Repeat_booking_uses_only_visible_visits_and_current_branch_offers()
    {
        var (tenantId, slug) = await app.CreateGrowthSalonAsync();
        var booking = $"/book/{slug}";
        const string mobile = "9000019121";
        using var client = Client();
        using var registered = await PostAsync(client, booking + "/login", booking + "/register",
            ("name", "Repeat visitor"), ("mobile", mobile), ("password", Password));
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);

        await using var db = app.Db(new FakeTenant(tenantId));
        var customer = await db.Customers.SingleAsync(c => c.Mobile == mobile);
        Assert.False(customer.PortalVerified);
        var other = db.Customers.Add(new Customer { FullName = "Other visitor", Mobile = "9000019122" }).Entity;
        var branch = db.Branches.Add(new Branch { Name = "Repeat branch" }).Entity;
        var available = db.Services.Add(new SalonService { Name = "Repeat trim", Price = 100m, DurationMinutes = 30 }).Entity;
        var removed = db.Services.Add(new SalonService { Name = "Repeat styling", Price = 200m, DurationMinutes = 15 }).Entity;
        await db.SaveChangesAsync();
        var stylist = db.Employees.Add(new Employee { FullName = "Repeat stylist", BranchId = branch.Id, Code = "REPEAT" }).Entity;
        db.ServiceBranches.AddRange(new ServiceBranch { ServiceId = available.Id, BranchId = branch.Id, Available = true, Price = 321.50m },
            new ServiceBranch { ServiceId = removed.Id, BranchId = branch.Id, Available = false });
        await db.SaveChangesAsync();

        Appointment Visit(int customerId, bool online, AppointmentStatus status = AppointmentStatus.Completed) => new()
        {
            CustomerId = customerId, BranchId = branch.Id, EmployeeId = stylist.Id, Status = status, BookedOnline = online,
            StartUtc = app.Clock.UtcNow.AddDays(-1), EndUtc = app.Clock.UtcNow.AddDays(-1).AddMinutes(45),
            Items = [new AppointmentItem { ServiceId = available.Id }, new AppointmentItem { ServiceId = removed.Id }]
        };
        var ownVisit = db.Appointments.Add(Visit(customer.Id, true)).Entity;
        var notRepeatable = new[] { Visit(other.Id, true), Visit(customer.Id, false), Visit(customer.Id, true, AppointmentStatus.Cancelled) };
        db.Appointments.AddRange(notRepeatable);
        await db.SaveChangesAsync();

        Assert.Contains("Book again", await client.GetStringAsync(booking + "/mine"));
        foreach (var visit in notRepeatable)
        {
            using var denied = await PostAsync(client, booking + "/mine", booking + "/repeat", ("id", visit.Id.ToString()));
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }

        using var repeated = await PostAsync(client, booking + "/mine", booking + "/repeat", ("id", ownVisit.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, repeated.StatusCode);
        var target = repeated.Headers.Location!.OriginalString;
        Assert.Equal($"{booking}?branchId={branch.Id}&serviceIds={available.Id}&employeeId={stylist.Id}", target);
        var page = await client.GetStringAsync(target);
        Assert.Contains("321.50", page);
        Assert.Contains("Some services from your previous visit are no longer available", page);
        Assert.DoesNotContain("Repeat styling", page);
        var date = app.Clock.Today.AddDays(2).ToString("yyyy-MM-dd");
        var staleBranchSelection = await client.GetStringAsync($"{target}&serviceIds={removed.Id}&date={date}");
        Assert.Contains("Some choices are unavailable at this branch", staleBranchSelection);
        Assert.DoesNotContain("name=\"time\"", staleBranchSelection);
        Assert.Contains("name=\"time\"", await client.GetStringAsync($"{target}&date={date}"));
        Assert.Equal(4, await db.Appointments.CountAsync(a => a.BranchId == branch.Id));
    }

    [Fact]
    public async Task Queue_position_is_branch_scoped_and_updates_when_the_visit_starts()
    {
        var (tenantId, slug) = await app.CreateGrowthSalonAsync();
        var booking = $"/book/{slug}";
        const string mobile = "9000019123";
        using var client = Client();
        using var registered = await PostAsync(client, booking + "/login", booking + "/register",
            ("name", "Queue visitor"), ("mobile", mobile), ("password", Password));
        Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);

        await using var db = app.Db(new FakeTenant(tenantId));
        var customerId = await db.Customers.Where(c => c.Mobile == mobile).Select(c => c.Id).SingleAsync();
        var other = db.Customers.Add(new Customer { FullName = "Private queue guest", Mobile = "9000019124" }).Entity;
        var branch = db.Branches.Add(new Branch { Name = "Queue branch" }).Entity;
        var otherBranch = db.Branches.Add(new Branch { Name = "Offsite queue" }).Entity;
        await db.SaveChangesAsync();
        var stylist = db.Employees.Add(new Employee { FullName = "Queue stylist", BranchId = branch.Id, Code = "QUEUE" }).Entity;
        var otherStylist = db.Employees.Add(new Employee { FullName = "Offsite stylist", BranchId = otherBranch.Id, Code = "OFFSITE" }).Entity;
        await db.SaveChangesAsync();
        var start = app.Clock.ToUtc(app.Clock.Today.ToDateTime(new TimeOnly(11, 0)));
        Appointment Visit(int guest, Employee staff, bool online, DateTime time) => new()
        {
            CustomerId = guest, BranchId = staff.BranchId, EmployeeId = staff.Id, Status = AppointmentStatus.Waiting,
            BookedOnline = online, StartUtc = time, EndUtc = time.AddMinutes(30)
        };
        db.Appointments.AddRange(Visit(other.Id, stylist, false, start), Visit(other.Id, otherStylist, false, start));
        var ownVisit = db.Appointments.Add(Visit(customerId, stylist, true, start.AddMinutes(30))).Entity;
        await db.SaveChangesAsync();

        using var queued = await client.GetAsync(booking + "/mine");
        Assert.True(queued.Headers.CacheControl?.NoStore);
        var page = await queued.Content.ReadAsStringAsync();
        Assert.Contains("At the salon", page);
        Assert.Contains("data-queue-position>2", page);
        Assert.DoesNotContain("Private queue guest", page);
        Assert.DoesNotContain("Offsite queue", page);

        await new AppointmentService(db, app.Clock).SetStatusAsync(ownVisit.Id, AppointmentStatus.InProgress);
        var inProgress = await client.GetStringAsync(booking + "/mine");
        Assert.Contains("InProgress", inProgress);
        Assert.DoesNotContain("data-queue-position", inProgress);
    }

    [Fact]
    public async Task A_number_the_salon_already_knows_cannot_be_claimed()
    {
        await using var db = app.Db(new FakeTenant(null));
        var tenant = await db.Tenants.SingleAsync(t => t.Slug == "glow-studio");
        db.ChangeTracker.Clear();
        await using var salon = app.Db(new FakeTenant(tenant.Id));
        salon.Customers.Add(new Domain.Entities.Customer { FullName = "Walk In", Mobile = "9000022222" });
        await salon.SaveChangesAsync();

        var client = Client();
        await PostAsync(client, "/book/glow-studio/login", "/book/glow-studio/register",
            ("name", "Someone Else"), ("mobile", "+919000022222"), ("password", Password));
        var mine = await client.GetAsync("/book/glow-studio/mine");
        Assert.Equal(HttpStatusCode.Redirect, mine.StatusCode);
        Assert.Null((await db.Customers.IgnoreQueryFilters().SingleAsync(c => c.Mobile == "9000022222")).PasswordHash);
    }

    [Fact]
    public async Task Otp_only_customer_can_sign_in_once_and_revoke_both_sessions_without_a_password()
    {
        const string mobile = "9000034567", login = "/book/glow-studio/login", mine = "/book/glow-studio/mine";
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.Where(t => t.Slug == "glow-studio").Select(t => t.Id).SingleAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var customer = db.Customers.Add(new Customer { FullName = "OTP test", Mobile = mobile }).Entity;
        await db.SaveChangesAsync();
        var messages = new CodeInbox();
        var portal = new PortalService(db, app.Clock, messages, new SubscriptionService(db, app.Clock));
        await portal.SendCodeAsync(mobile);
        await portal.SendCodeAsync(mobile);
        Assert.Equal(1, messages.Count);
        Assert.Equal(6, messages.Code.Length);
        Assert.NotEqual(messages.Code, customer.OtpHash);
        using var first = Client();
        using var second = Client();
        await PostAsync(first, login, "/book/glow-studio/codelogin", ("mobile", mobile), ("code", messages.Code));
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync(mine)).StatusCode);
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<BusinessException>(() => portal.SignInWithCodeAsync(mobile, messages.Code));
        await portal.SendCodeAsync(mobile);
        await PostAsync(second, login, "/book/glow-studio/codelogin", ("mobile", mobile), ("code", messages.Code));
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync(mine)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync(mine)).StatusCode);
        await PostAsync(first, mine, "/book/glow-studio/logout", ("allDevices", "true"));
        Assert.Equal(HttpStatusCode.Redirect, (await second.GetAsync(mine)).StatusCode);
        var saved = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == customer.Id);
        Assert.True(saved.PortalVerified);
        Assert.Null(saved.PasswordHash);
        Assert.Null(saved.OtpHash);
    }

    [Fact]
    public async Task Expired_and_exhausted_codes_are_rejected_and_concurrent_redemption_has_one_winner()
    {
        const string mobile = "9000034568";
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.Where(t => t.Slug == "glow-studio").Select(t => t.Id).SingleAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var customer = db.Customers.Add(new Customer { FullName = "OTP concurrency", Mobile = mobile }).Entity;
        await db.SaveChangesAsync();
        var messages = new CodeInbox();
        var portal = new PortalService(db, app.Clock, messages, new SubscriptionService(db, app.Clock));
        await portal.SendCodeAsync(mobile);
        customer.OtpExpiresUtc = app.Clock.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<BusinessException>(() => portal.SignInWithCodeAsync(mobile, messages.Code));
        await portal.SendCodeAsync(mobile);
        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<BusinessException>(() => portal.SignInWithCodeAsync(mobile, "invalid"));
        await Assert.ThrowsAsync<BusinessException>(() => portal.SignInWithCodeAsync(mobile, messages.Code));
        customer.OtpExpiresUtc = app.Clock.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        await portal.SendCodeAsync(mobile);
        async Task<bool> Redeem()
        {
            await using var attempt = app.Db(new FakeTenant(tenant));
            var service = new PortalService(attempt, app.Clock, messages, new SubscriptionService(attempt, app.Clock));
            try { await service.SignInWithCodeAsync(mobile, messages.Code); return true; }
            catch (BusinessException) { return false; }
        }
        Assert.Single(await Task.WhenAll(Redeem(), Redeem()), accepted => accepted);
    }

    private sealed class CodeInbox : IMessageSender
    {
        public int Count { get; private set; }
        public string Code { get; private set; } = "";
        public bool IsConfigured(MessageChannel channel) => channel == MessageChannel.Sms;
        public Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default)
        {
            Count++;
            Code = Regex.Match(body, "[0-9]{6}").Value;
            return Task.FromResult(new SendResult(true, false, null));
        }
    }

    [Fact]
    public async Task Unknown_salon_is_not_found() => Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/book/no-such-salon")).StatusCode);
}
