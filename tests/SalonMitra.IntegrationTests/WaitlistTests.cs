using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class WaitlistTests(AppFixture app)
{
    private record Ctx(int TenantId, int BranchId, int CustomerId, int EmployeeId, int ServiceId, DateOnly Day, TimeOnly Slot);

    /// <summary>A day when the first staff member has a free slot for a haircut, found from real availability.</summary>
    private async Task<Ctx> ArrangeAsync(int startDays)
    {
        await using var platform = app.Db(new FakeTenant(null));
        var id = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(id));
        var branch = (await db.Branches.FirstAsync()).Id;
        var service = (await db.Services.FirstAsync(s => s.Name == "Haircut")).Id;
        var customer = (await db.Customers.FirstAsync()).Id;
        var appointments = new AppointmentService(db, app.Clock);
        foreach (var employee in await db.Employees.Where(e => e.BranchId == branch && e.IsActive).ToListAsync())
            for (var d = startDays; d < startDays + 25; d++)
            {
                var day = app.Clock.Today.AddDays(d);
                var slots = (await appointments.SlotsAsync(branch, day, [service], employee.Id)).Where(s => s.EmployeeId == employee.Id).ToList();
                if (slots.Count > 3) return new(id, branch, customer, employee.Id, service, day, slots[1].Time);
            }
        throw new InvalidOperationException("The demo salon has no free day to test with.");
    }

    private WaitlistService Waitlist(AppDbContext db) => new(db, app.Clock, new AppointmentService(db, app.Clock));
    private AppDbContext Db(Ctx c) => app.Db(new FakeTenant(c.TenantId));

    [Fact]
    public async Task A_window_with_no_free_time_waits_and_one_with_a_free_time_matches()
    {
        var c = await ArrangeAsync(40);
        await using var db = Db(c);
        var none = await Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, c.EmployeeId, c.Day, new TimeOnly(1, 0), new TimeOnly(2, 0), null);
        Assert.Empty(await Waitlist(db).MatchesAsync(none));
        await Waitlist(db).CancelAsync(none.Id);
        var fits = await Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, c.Day, c.Slot, c.Slot.AddMinutes(30), null);
        Assert.NotEmpty(await Waitlist(db).MatchesAsync(fits));
        Assert.All(await Waitlist(db).MatchesAsync(fits), s => Assert.InRange(s.Time, c.Slot, c.Slot.AddMinutes(29)));
    }

    [Fact]
    public async Task Cancelling_a_booking_tells_the_salon_a_waiting_customer_can_have_the_slot_then_booking_removes_them()
    {
        var c = await ArrangeAsync(70);
        await using var db = Db(c);
        // Fill that exact time for that staff member so the waiting customer cannot fit.
        var booked = await new AppointmentService(db, app.Clock).BookAsync(new BookingRequest(c.BranchId, c.CustomerId, c.EmployeeId, c.Day.ToDateTime(c.Slot), [c.ServiceId], null));
        await using var db2 = Db(c);
        var entry = await Waitlist(db2).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, c.EmployeeId, c.Day, c.Slot, c.Slot.AddMinutes(15), "needs it for a function");
        Assert.Empty(await Waitlist(db2).MatchesAsync(entry));
        Assert.Null(entry.NotifiedUtc);

        await using var db3 = Db(c);
        await new AppointmentService(db3, app.Clock).SetStatusAsync(booked.Id, AppointmentStatus.Cancelled);
        await using var check = Db(c);
        var saved = await check.WaitlistEntries.SingleAsync(w => w.Id == entry.Id);
        Assert.NotNull(saved.NotifiedUtc);
        Assert.Contains(await check.Notifications.ToListAsync(), n => n.Url == "/Waitlist" && n.Title.Contains("slot is free"));

        var row = Assert.Single(await Waitlist(check).ListAsync(c.BranchId, false), r => r.Entry.Id == entry.Id);
        Assert.NotEmpty(row.Matches);
        var pick = row.Matches[0];
        var appointment = await Waitlist(check).BookAsync(entry.Id, pick.Time, pick.EmployeeId);
        await using var done = Db(c);
        Assert.Equal(WaitlistStatus.Booked, (await done.WaitlistEntries.SingleAsync(w => w.Id == entry.Id)).Status);
        Assert.Equal(appointment.Id, (await done.WaitlistEntries.SingleAsync(w => w.Id == entry.Id)).AppointmentId);
        await Assert.ThrowsAsync<BusinessException>(() => Waitlist(done).BookAsync(entry.Id, pick.Time, pick.EmployeeId));
    }

    [Fact]
    public async Task Bad_entries_and_other_salons_are_refused()
    {
        var c = await ArrangeAsync(100);
        await using var db = Db(c);
        await Assert.ThrowsAsync<BusinessException>(() => Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, app.Clock.Today.AddDays(-1), new TimeOnly(10, 0), new TimeOnly(12, 0), null));
        await Assert.ThrowsAsync<BusinessException>(() => Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, c.Day, new TimeOnly(12, 0), new TimeOnly(10, 0), null));
        await Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, c.Day, new TimeOnly(10, 0), new TimeOnly(12, 0), null);
        await Assert.ThrowsAsync<BusinessException>(() => Waitlist(db).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, c.Day, new TimeOnly(14, 0), new TimeOnly(16, 0), null));

        await using var platform = app.Db(new FakeTenant(null));
        var urban = (await platform.Tenants.SingleAsync(t => t.Slug == "urban-cuts")).Id;
        await using var other = app.Db(new FakeTenant(urban));
        Assert.Empty(await other.WaitlistEntries.ToListAsync());
        await Assert.ThrowsAsync<BusinessException>(() => Waitlist(other).AddAsync(c.BranchId, c.CustomerId, c.ServiceId, null, c.Day, new TimeOnly(10, 0), new TimeOnly(12, 0), null));
    }
}
