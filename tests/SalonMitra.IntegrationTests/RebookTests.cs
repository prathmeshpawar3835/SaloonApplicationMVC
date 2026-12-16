using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class RebookTests(AppFixture app)
{
    private record Ctx(int TenantId, int BranchId, int EmployeeId, int ServiceId);

    private class Sender(bool on) : IMessageSender
    {
        public bool IsConfigured(MessageChannel channel) => on && channel == MessageChannel.WhatsApp;
        public Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default) => Task.FromResult(new SendResult(true, false, null));
    }

    private RebookService Rebook(AppDbContext db, bool channel = true) =>
        new(db, app.Clock, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicUrl"] = "https://salon.example" }).Build(), new Sender(channel));

    private async Task<Ctx> ArrangeAsync()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var id = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(id));
        var branch = (await db.Branches.FirstAsync()).Id;
        var service = new SalonService { Name = "Rebook test " + Guid.NewGuid().ToString("N")[..6], Category = "Hair", DurationMinutes = 30, Price = 100, RebookAfterDays = 30 };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        return new(id, branch, (await db.Employees.FirstAsync(e => e.BranchId == branch && e.IsActive)).Id, service.Id);
    }

    private async Task<int> CustomerAsync(Ctx c, bool optedIn)
    {
        await using var db = app.Db(new FakeTenant(c.TenantId));
        var customer = new Customer { FullName = "Rani Rebook", Mobile = "9" + Random.Shared.Next(100000000, 999999999), MarketingOptIn = optedIn };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    }

    private async Task VisitAsync(Ctx c, int customerId, int daysAgo, AppointmentStatus status = AppointmentStatus.Completed, int serviceId = 0)
    {
        await using var db = app.Db(new FakeTenant(c.TenantId));
        var start = app.Clock.UtcNow.AddDays(-daysAgo);
        db.Appointments.Add(new Appointment { BranchId = c.BranchId, CustomerId = customerId, EmployeeId = c.EmployeeId, StartUtc = start, EndUtc = start.AddMinutes(30), Status = status, Items = [new AppointmentItem { ServiceId = serviceId == 0 ? c.ServiceId : serviceId }] });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_customer_past_the_service_interval_with_nothing_booked_is_due_and_a_recent_one_is_not()
    {
        var c = await ArrangeAsync();
        var overdue = await CustomerAsync(c, true);
        var fresh = await CustomerAsync(c, true);
        var booked = await CustomerAsync(c, true);
        await VisitAsync(c, overdue, 45);
        await VisitAsync(c, fresh, 10);
        await VisitAsync(c, booked, 45);
        await VisitAsync(c, booked, -5, AppointmentStatus.Confirmed);

        await using var db = app.Db(new FakeTenant(c.TenantId));
        var due = await Rebook(db).DueAsync();
        var row = Assert.Single(due, d => d.CustomerId == overdue);
        Assert.Equal((30, 45, "Service setting"), (row.EveryDays, row.DaysSince, row.Basis));
        Assert.DoesNotContain(due, d => d.CustomerId == fresh);
        Assert.DoesNotContain(due, d => d.CustomerId == booked);
    }

    [Fact]
    public async Task Without_a_service_setting_the_customers_own_gap_is_used_and_one_visit_is_not_enough()
    {
        var c = await ArrangeAsync();
        await using (var db = app.Db(new FakeTenant(c.TenantId))) { (await db.Services.SingleAsync(s => s.Id == c.ServiceId)).RebookAfterDays = null; await db.SaveChangesAsync(); }
        var regular = await CustomerAsync(c, true);
        var once = await CustomerAsync(c, true);
        await VisitAsync(c, regular, 130); await VisitAsync(c, regular, 100); await VisitAsync(c, regular, 70); // every 30 days, last one 70 days ago
        await VisitAsync(c, once, 200);
        await using var check = app.Db(new FakeTenant(c.TenantId));
        var due = await Rebook(check).DueAsync();
        var row = Assert.Single(due, d => d.CustomerId == regular);
        Assert.Equal((30, "Usual gap"), (row.EveryDays, row.Basis));
        Assert.DoesNotContain(due, d => d.CustomerId == once);
    }

    [Fact]
    public async Task Messages_go_only_to_customers_who_agreed_once_in_30_days_and_calling_also_pauses_the_list()
    {
        var c = await ArrangeAsync();
        var yes = await CustomerAsync(c, true);
        var no = await CustomerAsync(c, false);
        await VisitAsync(c, yes, 60); await VisitAsync(c, no, 60);

        await using var db = app.Db(new FakeTenant(c.TenantId));
        await Rebook(db).SendAsync(yes, c.ServiceId);
        await using var check = app.Db(new FakeTenant(c.TenantId));
        Assert.Contains(await check.Messages.ToListAsync(), m => m.DedupeKey!.StartsWith($"rebook:{yes}:") && m.Body.Contains("/book/glow-studio"));
        Assert.DoesNotContain(await Rebook(check).DueAsync(), d => d.CustomerId == yes);
        await Assert.ThrowsAsync<BusinessException>(() => Rebook(check).SendAsync(yes, c.ServiceId));

        var refused = await Assert.ThrowsAsync<BusinessException>(() => Rebook(check).SendAsync(no, c.ServiceId));
        Assert.Contains("not agreed", refused.Message);
        await Rebook(check).MarkContactedAsync(no, c.ServiceId);
        Assert.DoesNotContain(await Rebook(check).DueAsync(), d => d.CustomerId == no);
        await Assert.ThrowsAsync<BusinessException>(() => Rebook(check, channel: false).SendAsync(yes, c.ServiceId));
    }

    [Fact]
    public async Task The_job_messages_only_salons_that_switched_it_on()
    {
        var c = await ArrangeAsync();
        var customer = await CustomerAsync(c, true);
        await VisitAsync(c, customer, 60);
        async Task SetAsync(bool on) { await using var db = app.Db(new FakeTenant(c.TenantId)); (await db.Tenants.SingleAsync(t => t.Id == c.TenantId)).AutoRebookPrompts = on; await db.SaveChangesAsync(); }
        await using var job = app.Db(new FakeTenant(null));
        await Rebook(job).QueueAutoAsync();
        await using var off = app.Db(new FakeTenant(c.TenantId));
        Assert.DoesNotContain(await off.Messages.ToListAsync(), m => m.DedupeKey!.StartsWith($"rebook:{customer}:"));
        await SetAsync(true);
        try
        {
            await using var job2 = app.Db(new FakeTenant(null));
            Assert.True(await Rebook(job2).QueueAutoAsync() >= 1);
            await using var on = app.Db(new FakeTenant(c.TenantId));
            Assert.Contains(await on.Messages.ToListAsync(), m => m.DedupeKey!.StartsWith($"rebook:{customer}:"));
            await using var job3 = app.Db(new FakeTenant(null));
            await Rebook(job3).QueueAutoAsync();
            Assert.Equal(1, await on.Messages.CountAsync(m => m.DedupeKey!.StartsWith($"rebook:{customer}:")));
        }
        finally { await SetAsync(false); }
    }
}
