using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ConcurrencyTests(AppFixture app)
{
    private async Task<(int TenantId, int BranchId)> NewSalonAsync()
    {
        var slug = "x-" + Guid.NewGuid().ToString("N")[..10];
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", $"owner@{slug}.test", app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        return (tenantId, (await db.Branches.SingleAsync()).Id);
    }

    /// <summary>Runs the same action on separate database contexts at the same moment.</summary>
    private async Task<int> RaceAsync(int tenantId, int times, Func<Infrastructure.Data.AppDbContext, Task> action)
    {
        var results = await Task.WhenAll(Enumerable.Range(0, times).Select(_ => Task.Run(async () =>
        {
            await using var db = app.Db(new FakeTenant(tenantId));
            try { await action(db); return true; }
            catch (BusinessException) { return false; }
        })));
        return results.Count(ok => ok);
    }

    [Fact]
    public async Task Different_stylists_cannot_use_the_same_last_monthly_booking_allowance()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var services = db.Services.Add(new SalonService { Name = "Monthly limit cut", Price = 100, DurationMinutes = 30 }).Entity;
        var customer = db.Customers.Add(new Customer { FullName = "Limit test", Mobile = "9000013421" }).Entity;
        var staff = Enumerable.Range(1, 2).Select(n =>
            db.Employees.Add(new Employee { FullName = $"Limit staff {n}", Code = $"LIMIT-{n}", BranchId = branchId }).Entity).ToArray();
        await db.Subscriptions.Where(s => s.TenantId == tenantId).ExecuteUpdateAsync(u => u.SetProperty(s => s.MaxAppointments, 1));
        await db.SaveChangesAsync();
        var tomorrow = app.Clock.Today.AddDays(1);
        var start = tomorrow.ToDateTime(new TimeOnly(11, 0));
        async Task<bool> Book(Employee stylist)
        {
            await using var attempt = app.Db(new FakeTenant(tenantId));
            try
            {
                await new AppointmentService(attempt, app.Clock).BookAsync(new BookingRequest(branchId, customer.Id, stylist.Id, start, [services.Id], null));
                return true;
            }
            catch (BusinessException ex) when (ex.Message.Contains("appointments a month")) { return false; }
        }
        Assert.Single(await Task.WhenAll(staff.Select(Book)), booked => booked);
        Assert.Equal(1, await db.Appointments.CountAsync());
    }

    [Fact]
    public async Task A_customer_cannot_hold_more_than_three_upcoming_online_bookings_concurrently()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var service = db.Services.Add(new SalonService { Name = "Online cut", Price = 100, DurationMinutes = 30 }).Entity;
        var customer = db.Customers.Add(new Customer { FullName = "Online limit", Mobile = "9000013423" }).Entity;
        var stylist = db.Employees.Add(new Employee { FullName = "Online staff", Code = "ONLINE", BranchId = branchId }).Entity;
        await db.SaveChangesAsync();
        var day = app.Clock.Today.AddDays(1);
        BookingRequest Request(int hour, bool online = true) => new(branchId, customer.Id, stylist.Id,
            day.ToDateTime(new TimeOnly(hour, 0)), [service.Id], null, online);
        var appointments = new AppointmentService(db, app.Clock);
        var first = await appointments.BookAsync(Request(10));
        await appointments.BookAsync(Request(11));
        await appointments.BookAsync(Request(12, online: false));

        async Task<bool> Attempt(int hour)
        {
            await using var attempt = app.Db(new FakeTenant(tenantId));
            try
            {
                await new AppointmentService(attempt, app.Clock).BookAsync(Request(hour));
                return true;
            }
            catch (BusinessException ex) when (ex.Message.Contains("upcoming online bookings")) { return false; }
        }
        Assert.Single(await Task.WhenAll(Attempt(13), Attempt(14)), booked => booked);
        Assert.Equal(3, await db.Appointments.CountAsync(a => a.BookedOnline));

        await appointments.SetStatusAsync(first.Id, AppointmentStatus.Cancelled);
        await appointments.BookAsync(Request(15));
        Assert.Equal(3, await db.Appointments.CountAsync(a => a.BookedOnline && a.Status == AppointmentStatus.Confirmed));
    }

    [Fact]
    public async Task Walk_in_is_saved_as_waiting_and_uses_the_same_booking_allowance()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var service = db.Services.Add(new SalonService { Name = "Walk-in cut", Price = 100, DurationMinutes = 30 }).Entity;
        var customer = db.Customers.Add(new Customer { FullName = "Walk-in test", Mobile = "9000013422" }).Entity;
        var stylist = db.Employees.Add(new Employee { FullName = "Walk-in staff", Code = "WALK-IN", BranchId = branchId }).Entity;
        await db.Subscriptions.Where(s => s.TenantId == tenantId).ExecuteUpdateAsync(u => u.SetProperty(s => s.MaxAppointments, 1));
        await db.SaveChangesAsync();

        var clock = new SalonClock(new FixedTimeProvider(app.Clock.ToUtc(app.Clock.Today.ToDateTime(new TimeOnly(11, 0)))));
        var appointments = new AppointmentService(db, clock);
        var walkIn = await appointments.WalkInAsync(branchId, customer.Id, stylist.Id, [service.Id], "Queue test");

        var persisted = await db.Appointments.AsNoTracking().Include(a => a.Items).SingleAsync();
        Assert.Equal(walkIn.Id, persisted.Id);
        Assert.True(persisted.IsWalkIn);
        Assert.Equal(AppointmentStatus.Waiting, persisted.Status);
        Assert.Equal(service.Id, Assert.Single(persisted.Items).ServiceId);

        var nextSlot = clock.Today.AddDays(1).ToDateTime(new TimeOnly(11, 0));
        var error = await Assert.ThrowsAsync<BusinessException>(() => appointments.BookAsync(
            new BookingRequest(branchId, customer.Id, stylist.Id, nextSlot, [service.Id], null)));
        Assert.Contains("appointments a month", error.Message);
    }

    private sealed class FixedTimeProvider(DateTime utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utc);
    }

    [Fact]
    public async Task Stock_removals_at_the_same_time_never_go_below_zero()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var product = new Product { Name = "Wax", Sku = "WAX" };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = branchId, ProductId = product.Id, Quantity = 3 });
        await db.SaveChangesAsync();

        var succeeded = await RaceAsync(tenantId, 8, d => new BillingService(d, app.Clock).AdjustStockAsync(branchId, product.Id, -1, "race"));

        Assert.Equal(3, succeeded);
        Assert.Equal(0, (await db.Stocks.AsNoTracking().SingleAsync()).Quantity);
        Assert.Equal(3, await db.StockMovements.CountAsync());
    }

    [Fact]
    public async Task The_same_bill_sent_many_times_is_saved_once()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var service = new SalonService { Name = "Cut", Price = 100, DurationMinutes = 30, GstPercent = 0 };
        db.Services.Add(service);
        await db.SaveChangesAsync();
        var request = new BillRequest(Guid.NewGuid(), branchId, null, null, [new BillItem(ItemKind.Service, service.Id, 1, null, 0)], 0,
            [new BillPayment(PaymentMode.Cash, 100, null)]);

        await RaceAsync(tenantId, 6, d => new BillingService(d, app.Clock).CreateAsync(request));

        Assert.Equal(1, await db.Invoices.CountAsync());
        Assert.Equal(1, await db.Payments.CountAsync());
    }

    [Fact]
    public async Task Payroll_run_twice_at_once_gives_each_person_one_payslip()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        db.Employees.Add(new Employee { BranchId = branchId, FullName = "Asha", Designation = "Stylist", SalaryKind = SalaryKind.Monthly, SalaryAmount = 10000 });
        await db.SaveChangesAsync();

        await RaceAsync(tenantId, 4, d => new HrService(d, app.Clock).GenerateAsync(app.Clock.Today.Year, app.Clock.Today.Month));

        Assert.Equal(1, await db.Payslips.CountAsync());
    }

    [Fact]
    public async Task Payment_callbacks_arriving_together_activate_once()
    {
        var (tenantId, _) = await NewSalonAsync();
        using var scope = app.Services.CreateScope();
        var commerce = scope.ServiceProvider.GetRequiredService<CommerceService>();
        await using var db = app.Db(new FakeTenant(null));
        var plan = await db.Plans.SingleAsync(p => p.Code == "UNLIMITED");
        var invoice = await commerce.CreateInvoiceAsync(tenantId, plan.Id, null);
        var orderId = "order_" + Guid.NewGuid().ToString("N");
        db.PaymentOrders.Add(new PaymentOrder { TenantId = tenantId, Purpose = PaymentPurpose.Subscription, ReferenceId = invoice.Id, Amount = invoice.Total, ProviderOrderId = orderId });
        await db.SaveChangesAsync();
        var before = await db.Subscriptions.CountAsync(s => s.TenantId == tenantId);
        var body = System.Text.Json.JsonSerializer.Serialize(new { @event = "payment.captured", payload = new { payment = new { entity =
            new { id = "pay_r", order_id = orderId, amount = (long)(invoice.Total * 100m), currency = "INR", status = "captured", captured = true } } } });
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(AppFixture.WebhookSecret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(async n =>
        {
            var message = new HttpRequestMessage(HttpMethod.Post, "/pay/webhook") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            message.Headers.Add("X-Razorpay-Signature", signature);
            message.Headers.Add("X-Razorpay-Event-Id", $"evt_{orderId}_{n}");
            var response = await app.Browser().SendAsync(message);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }));

        Assert.Equal(before + 1, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));
    }
}
