using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ServiceTests(AppFixture app)
{
    private record Salon(int TenantId, int BranchId, int CustomerId, int EmployeeId, int ServiceId, int ProductId);

    private async Task<Salon> SalonAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        var id = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(id));
        return new(id, (await db.Branches.FirstAsync()).Id, (await db.Customers.FirstAsync()).Id,
            (await db.Employees.FirstAsync()).Id, (await db.Services.FirstAsync(s => s.Name == "Haircut")).Id, (await db.Products.FirstAsync()).Id);
    }

    private BookingRequest Booking(Salon s, int daysAhead, int hour) =>
        new(s.BranchId, s.CustomerId, s.EmployeeId, app.Clock.Now.Date.AddDays(daysAhead).AddHours(hour), [s.ServiceId], null);

    [Fact]
    public async Task A_salon_sees_only_its_own_data()
    {
        var glow = await SalonAsync("glow-studio");
        var urban = await SalonAsync("urban-cuts");
        await using var db = app.Db(new FakeTenant(glow.TenantId));
        Assert.All(await db.Customers.ToListAsync(), c => Assert.Equal(glow.TenantId, c.TenantId));
        Assert.Null(await db.Customers.SingleOrDefaultAsync(c => c.Id == urban.CustomerId));
        Assert.Null(await db.Products.SingleOrDefaultAsync(p => p.Id == urban.ProductId));

        await using var nobody = app.Db(new FakeTenant(null));
        Assert.Empty(await nobody.Customers.ToListAsync());
    }

    [Fact]
    public async Task Another_salons_ids_cannot_be_booked_billed_or_written()
    {
        var glow = await SalonAsync("glow-studio");
        var urban = await SalonAsync("urban-cuts");
        await using var db = app.Db(new FakeTenant(glow.TenantId));
        var appointments = new AppointmentService(db, app.Clock);
        await Assert.ThrowsAsync<BusinessException>(() => appointments.BookAsync(Booking(glow, 3, 10) with { CustomerId = urban.CustomerId }));
        await Assert.ThrowsAsync<BusinessException>(() => new BillingService(db, app.Clock).CreateAsync(
            new(Guid.NewGuid(), glow.BranchId, null, null, [new(ItemKind.Product, urban.ProductId, 1, null, 0)], 0, [])));

        db.ChangeTracker.Clear();
        var stolen = new Customer { Id = urban.CustomerId, TenantId = urban.TenantId, FullName = "x", Mobile = "1" };
        db.Customers.Update(stolen);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_branch_user_cannot_see_or_write_another_branch()
    {
        var glow = await SalonAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(glow.TenantId, glow.BranchId + 1000));
        Assert.Empty(await db.Employees.ToListAsync());
        db.Attendances.Add(new Attendance { BranchId = glow.BranchId, EmployeeId = glow.EmployeeId, Date = app.Clock.Today });
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Simultaneous_requests_cannot_double_book_a_stylist()
    {
        var glow = await SalonAsync("glow-studio");
        await using var fixture = app.Db(new FakeTenant(glow.TenantId));
        var stylist = await fixture.Employees.SingleAsync(e => e.Id == glow.EmployeeId);
        var availability = new AppointmentService(fixture, app.Clock);
        BookingRequest? booking = null;
        for (var offset = 5; offset < 12 && booking is null; offset++)
        {
            var date = app.Clock.Today.AddDays(offset);
            var slots = await availability.SlotsAsync(stylist.BranchId, date, [glow.ServiceId], stylist.Id);
            if (slots.FirstOrDefault() is { } slot)
                booking = new BookingRequest(stylist.BranchId, glow.CustomerId, stylist.Id, date.ToDateTime(slot.Time), [glow.ServiceId], null);
        }
        Assert.NotNull(booking);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = app.Db(new FakeTenant(glow.TenantId));
            try { await new AppointmentService(db, app.Clock).BookAsync(booking); return true; }
            catch (BusinessException) { return false; }
        }));
        Assert.Equal(1, attempts.Count(booked => booked));
    }

    [Fact]
    public async Task Billing_updates_stock_loyalty_and_commission_once_and_refund_reverses_them()
    {
        var glow = await SalonAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(glow.TenantId));
        var billing = new BillingService(db, app.Clock);
        var stockBefore = (await db.Stocks.AsNoTracking().SingleAsync(s => s.ProductId == glow.ProductId)).Quantity;
        var pointsBefore = (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == glow.CustomerId)).LoyaltyPoints;
        var request = new BillRequest(Guid.NewGuid(), glow.BranchId, glow.CustomerId, null,
            [new(ItemKind.Service, glow.ServiceId, 1, glow.EmployeeId, 0), new(ItemKind.Product, glow.ProductId, 2, null, 0)],
            0, [new(PaymentMode.Cash, 500, null), new(PaymentMode.Upi, 798, "ref1")]);

        var invoice = await billing.CreateAsync(request);
        var again = await billing.CreateAsync(request);

        Assert.Equal(invoice.Id, again.Id);
        Assert.Equal(1298m, invoice.Total);
        Assert.Equal(30m, invoice.Lines.Sum(l => l.Commission));
        Assert.Equal(stockBefore - 2, (await db.Stocks.AsNoTracking().SingleAsync(s => s.ProductId == glow.ProductId)).Quantity);
        Assert.Equal(pointsBefore + 12, (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == glow.CustomerId)).LoyaltyPoints);

        await billing.RefundAsync(invoice.Id, PaymentMode.Cash);
        await Assert.ThrowsAsync<BusinessException>(() => billing.RefundAsync(invoice.Id, PaymentMode.Cash));
        Assert.Equal(stockBefore, (await db.Stocks.AsNoTracking().SingleAsync(s => s.ProductId == glow.ProductId)).Quantity);
        Assert.Equal(pointsBefore, (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == glow.CustomerId)).LoyaltyPoints);
        Assert.Equal(0m, await db.Payments.Where(p => p.InvoiceId == invoice.Id).SumAsync(p => p.Amount));
    }

    [Fact]
    public async Task Two_counters_cannot_sell_the_same_last_units()
    {
        var urban = await SalonAsync("urban-cuts");
        var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            await using var db = app.Db(new FakeTenant(urban.TenantId));
            try
            {
                // 20 in stock: only one sale of 15 can succeed.
                await new BillingService(db, app.Clock).CreateAsync(new(Guid.NewGuid(), urban.BranchId, urban.CustomerId, null,
                    [new(ItemKind.Product, urban.ProductId, 15, null, 0)], 0, []));
                return true;
            }
            catch (BusinessException) { return false; }
        }));
        Assert.Equal(1, results.Count(sold => sold));
        await using var check = app.Db(new FakeTenant(urban.TenantId));
        Assert.Equal(5m, (await check.Stocks.SingleAsync(s => s.ProductId == urban.ProductId && s.BranchId == urban.BranchId)).Quantity);
        Assert.Single(await check.Invoices.ToListAsync());
    }
}
