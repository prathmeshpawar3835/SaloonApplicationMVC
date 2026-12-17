using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;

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
    public async Task A_passwordless_customer_can_use_one_time_codes_export_data_and_revoke_every_device()
    {
        const string root = "/book/glow-studio";
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = await platform.Tenants.Where(t => t.Slug == "glow-studio").Select(t => t.Id).SingleAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var customer = new Customer { FullName = "Code Login", Mobile = "9000033333", PrivateNotes = "Owner-only note" };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        async Task IssueCodeAsync(string code)
        {
            var row = await db.Customers.SingleAsync(c => c.Id == customer.Id);
            row.OtpHash = new PasswordHasher<Customer>().HashPassword(row, code);
            row.OtpExpiresUtc = app.Clock.UtcNow.AddMinutes(10);
            row.OtpAttempts = 0;
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        using var first = Client();
        using var second = Client();
        using var outsider = Client();
        await IssueCodeAsync("123456");
        using var firstSignIn = await PostAsync(first, root + "/login", root + "/codelogin", ("mobile", customer.Mobile), ("code", "123456"));
        Assert.Equal(HttpStatusCode.Redirect, firstSignIn.StatusCode);
        using var reusedCode = await PostAsync(outsider, root + "/login", root + "/codelogin", ("mobile", customer.Mobile), ("code", "123456"));
        Assert.Equal(HttpStatusCode.Redirect, (await outsider.GetAsync(root + "/account")).StatusCode);

        await IssueCodeAsync("654321");
        using var secondSignIn = await PostAsync(second, root + "/login", root + "/codelogin", ("mobile", customer.Mobile), ("code", "654321"));
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync(root + "/account")).StatusCode);
        using var export = await PostAsync(first, root + "/account", root + "/account/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        var json = await export.Content.ReadAsStringAsync();
        Assert.Contains("Code Login", json);
        Assert.DoesNotContain("Owner-only note", json);
        Assert.DoesNotContain("OtpHash", json);

        using var deletion = await PostAsync(first, root + "/account", root + "/account/deletion-request");
        Assert.Equal(HttpStatusCode.Redirect, deletion.StatusCode);
        Assert.NotNull(await db.Customers.Where(c => c.Id == customer.Id).Select(c => c.DeletionRequestedUtc).SingleAsync());
        using var revoked = await PostAsync(first, root + "/account", root + "/account/logout-all");
        Assert.Equal(HttpStatusCode.Redirect, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await second.GetAsync(root + "/account")).StatusCode);
    }

    [Fact]
    public async Task Unknown_salon_is_not_found() => Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/book/no-such-salon")).StatusCode);
}
