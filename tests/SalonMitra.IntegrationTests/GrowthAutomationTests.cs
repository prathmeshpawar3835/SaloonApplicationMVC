using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Areas.Owner.Controllers;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class GrowthAutomationTests(AppFixture app)
{
    private sealed class FakeSender(bool whatsApp) : IMessageSender
    {
        public bool IsConfigured(MessageChannel channel) => whatsApp && channel == MessageChannel.WhatsApp;
        public Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default) => Task.FromResult(new SendResult(true, false, null));
    }

    private async Task<int> TenantAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        return (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
    }

    private static string Phone() => "8" + Random.Shared.NextInt64(100000000, 999999999);

    /// <summary>A customer with finalized bills made this many days ago.</summary>
    private async Task<int> CustomerWithBillsAsync(int tenant, bool optIn, params (int DaysAgo, decimal Total)[] bills)
    {
        await using var db = app.Db(new FakeTenant(tenant));
        var branch = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var customer = new Customer { FullName = "Crm " + Guid.NewGuid().ToString("N")[..6], Mobile = Phone(), MarketingOptIn = optIn };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        foreach (var (daysAgo, total) in bills)
        {
            var invoice = new Invoice { BranchId = branch.Id, CustomerId = customer.Id, Number = "CRM-" + Guid.NewGuid().ToString("N")[..10], RequestId = Guid.NewGuid(), Status = InvoiceStatus.Finalized, Total = total, Paid = total };
            db.Invoices.Add(invoice);
            await db.SaveChangesAsync();
            var when = app.Clock.UtcNow.AddDays(-daysAgo);
            await db.Invoices.Where(i => i.Id == invoice.Id).ExecuteUpdateAsync(u => u.SetProperty(i => i.CreatedDate, when));
        }
        return customer.Id;
    }

    [Fact]
    public async Task Customer_groups_follow_the_documented_rules()
    {
        var tenant = await TenantAsync("glow-studio");
        var vip = await CustomerWithBillsAsync(tenant, true, (10, 600), (40, 600), (70, 600), (100, 600), (130, 600));
        var rich = await CustomerWithBillsAsync(tenant, true, (20, 12000));
        var fresh = await CustomerWithBillsAsync(tenant, true, (3, 500));
        var once = await CustomerWithBillsAsync(tenant, true, (45, 500));
        var slipping = await CustomerWithBillsAsync(tenant, true, (200, 500), (75, 500));
        var lapsed = await CustomerWithBillsAsync(tenant, true, (120, 500));

        await using var db = app.Db(new FakeTenant(tenant));
        var crm = new CrmService(db, app.Clock);
        var counts = await crm.CountsAsync();
        Assert.Equal(CrmService.Segments.Length, counts.Count);

        // Five bills inside a year (the 130-day-old one counts, the dates are all within 12 months) or one large spend makes a best customer.
        var vips = await crm.IdsAsync("vip");
        Assert.Contains(vip, vips); Assert.Contains(rich, vips); Assert.DoesNotContain(fresh, vips);
        Assert.Contains(fresh, await crm.IdsAsync("new")); Assert.DoesNotContain(once, await crm.IdsAsync("new"));
        Assert.Contains(once, await crm.IdsAsync("onevisit")); Assert.DoesNotContain(fresh, await crm.IdsAsync("onevisit"));
        Assert.Contains(slipping, await crm.IdsAsync("lapsed60")); Assert.DoesNotContain(lapsed, await crm.IdsAsync("lapsed60"));
        Assert.Contains(lapsed, await crm.IdsAsync("lapsed90")); Assert.DoesNotContain(slipping, await crm.IdsAsync("lapsed90"));
        Assert.Empty(await crm.IdsAsync("not-a-group"));

        await using var other = app.Db(new FakeTenant(await TenantAsync("urban-cuts")));
        Assert.DoesNotContain(vip, await new CrmService(other, app.Clock).IdsAsync("vip"));
    }

    [Fact]
    public async Task Win_back_messages_go_once_per_lapse_and_only_to_opted_in_customers_on_a_ready_channel()
    {
        var tenant = await TenantAsync("glow-studio");
        var willing = await CustomerWithBillsAsync(tenant, true, (100, 800));
        var refused = await CustomerWithBillsAsync(tenant, false, (100, 800));
        var recent = await CustomerWithBillsAsync(tenant, true, (10, 800));
        await using (var platform = app.Db(new FakeTenant(null)))
            await platform.Tenants.Where(t => t.Id == tenant).ExecuteUpdateAsync(u => u.SetProperty(t => t.AutoWinBack, true).SetProperty(t => t.WinBackDays, 90));
        try
        {
            await using var db = app.Db(new FakeTenant(null));
            var mobiles = await db.Customers.IgnoreQueryFilters().Where(c => new[] { willing, refused, recent }.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Mobile);
            await new MessageQueue(db, new FakeSender(false), app.Clock).RunCustomerDayAsync();
            Assert.Empty(await db.Messages.IgnoreQueryFilters().Where(m => m.TenantId == tenant && mobiles.Values.Contains(m.Recipient)).ToListAsync()); // no channel set up: nothing queued

            await new MessageQueue(db, new FakeSender(true), app.Clock).RunCustomerDayAsync();
            await new MessageQueue(db, new FakeSender(true), app.Clock).RunCustomerDayAsync(); // second run the same day
            var sent = await db.Messages.IgnoreQueryFilters().Where(m => m.TenantId == tenant && mobiles.Values.Contains(m.Recipient)).ToListAsync();
            var one = Assert.Single(sent);
            Assert.Equal(mobiles[willing], one.Recipient);
            Assert.Contains("miss you", one.Body);
        }
        finally
        {
            await using var platform = app.Db(new FakeTenant(null));
            await platform.Tenants.Where(t => t.Id == tenant).ExecuteUpdateAsync(u => u.SetProperty(t => t.AutoWinBack, false));
        }
    }

    [Fact]
    public async Task A_smaller_plan_is_refused_while_the_salon_still_uses_more_than_it_allows()
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var subscriptions = new SubscriptionService(db, app.Clock);
        var tiny = new SubscriptionPlan { Name = "Tiny", Code = "TINY", MaxBranches = 0, MaxStaff = 0, MaxCustomers = 0 };
        var problems = await subscriptions.FitProblemsAsync(tenant, tiny);
        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, p => p.StartsWith("Branches"));
        var roomy = new SubscriptionPlan { Name = "Roomy", Code = "ROOMY", MaxBranches = 1000, MaxStaff = null, MaxCustomers = 100000 };
        Assert.Empty(await subscriptions.FitProblemsAsync(tenant, roomy));
    }

    [Fact]
    public async Task The_setup_checklist_ticks_itself_from_real_data_and_messaging_is_not_ticked_until_a_channel_exists()
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var without = await SetupSteps.ComputeAsync(db, new FakeSender(false), tenant);
        var with = await SetupSteps.ComputeAsync(db, new FakeSender(true), tenant);
        Assert.Equal(9, without.Count);
        Assert.False(without.Single(s => s.Title.StartsWith("Connect")).Done);
        Assert.True(with.Single(s => s.Title.StartsWith("Connect")).Done);
        Assert.True(without.Single(s => s.Title == "Add your services").Done); // the demo salon has services
    }

    [Fact]
    public async Task The_earliest_free_times_come_back_in_order_inside_the_search_window()
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var branch = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var service = await db.Services.Where(s => s.IsActive).OrderBy(s => s.Id).FirstAsync();
        var found = await new AppointmentService(db, app.Clock).EarliestAsync(branch.Id, [service.Id], 14, null, 5);
        Assert.NotEmpty(found);
        Assert.True(found.Count <= 5);
        Assert.Equal(found.OrderBy(f => f.Date.ToDateTime(f.Slot.Time)).ToList(), found.ToList());
        Assert.All(found, f => Assert.True(f.Date >= app.Clock.Today && f.Date <= app.Clock.Today.AddDays(14) && f.Date.ToDateTime(f.Slot.Time) > app.Clock.Now));
        Assert.Empty(await new AppointmentService(db, app.Clock).EarliestAsync(branch.Id, [], 14));
    }

    [Fact]
    public void Salary_permission_opens_the_payroll_page_for_reading_only_and_every_change_stays_with_the_owner()
    {
        var type = typeof(SalonMitra.Web.Areas.Owner.Controllers.PayrollController);
        Assert.Contains(type.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(), a => a.Policy == "perm:salary");
        foreach (var name in new[] { "Generate", "Adjust", "Delete", "Approve", "Pay", "Advance" })
        {
            var method = type.GetMethod(name)!;
            Assert.Contains(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true).Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>(), a => a.Roles == "Owner");
        }
        Assert.Contains(SalonMitra.Infrastructure.Identity.Permissions.Salary, SalonMitra.Infrastructure.Identity.Permissions.All);
    }

    [Fact]
    public void The_poster_qr_is_an_svg_for_the_link_and_nothing_else()
    {
        var svg = Barcode.Qr("https://salon.example/queue/glow-studio/join?branchId=1");
        Assert.StartsWith("<svg", svg);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
    }
}
