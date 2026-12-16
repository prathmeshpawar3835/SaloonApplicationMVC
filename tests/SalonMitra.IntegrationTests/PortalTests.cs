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
