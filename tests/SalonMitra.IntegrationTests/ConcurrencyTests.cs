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
    public async Task Parallel_online_bookings_cannot_exceed_the_upcoming_customer_limit()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var customer = new Customer { FullName = "Booking test", Mobile = "9000000012" };
        var service = new SalonService { Name = "Haircut", DurationMinutes = 30 };
        var employees = Enumerable.Range(1, 4).Select(i => new Employee { BranchId = branchId, FullName = $"Stylist {i}" }).ToArray();
        db.AddRange(customer, service);
        db.Employees.AddRange(employees);
        await db.SaveChangesAsync();
        var when = app.Clock.Today.AddDays(2).ToDateTime(new TimeOnly(11, 0));
        var next = -1;

        var succeeded = await RaceAsync(tenantId, employees.Length, context =>
        {
            var employee = employees[Interlocked.Increment(ref next)];
            return new AppointmentService(context, app.Clock).BookAsync(
                new BookingRequest(branchId, customer.Id, employee.Id, when, [service.Id], null, Online: true, NotifySalon: true));
        });

        Assert.Equal(AppointmentService.MaxUpcomingOnline, succeeded);
        Assert.Equal(succeeded, await db.Appointments.CountAsync(a => a.CustomerId == customer.Id));
        Assert.Equal(succeeded, await db.Notifications.CountAsync(n => n.Title.StartsWith("Online booking: Booking test")));
    }

    [Fact]
    public async Task Booking_slots_and_writes_both_exclude_a_scheduled_shift_break()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var shift = new Shift { Name = "Day", Start = new(9, 0), End = new(18, 0), BreakStartsAt = new(12, 0), BreakMinutes = 60 };
        var customer = new Customer { FullName = "Asha", Mobile = "9000000013" };
        var product = new SalonService { Name = "Haircut", DurationMinutes = 30 };
        db.AddRange(shift, customer, product);
        await db.SaveChangesAsync();
        var employee = new Employee { BranchId = branchId, FullName = "Stylist", ShiftId = shift.Id };
        db.Employees.Add(employee);
        await db.SaveChangesAsync();
        var date = app.Clock.Today.AddDays(2);
        var service = new AppointmentService(db, app.Clock);

        var times = await service.SlotsAsync(branchId, date, [product.Id], employee.Id);
        Assert.Contains(times, s => s.Time == new TimeOnly(11, 30));
        Assert.DoesNotContain(times, s => s.Time >= new TimeOnly(11, 45) && s.Time < new TimeOnly(13, 0));
        Assert.Contains(times, s => s.Time == new TimeOnly(13, 0));
        await Assert.ThrowsAsync<BusinessException>(() => service.BookAsync(
            new BookingRequest(branchId, customer.Id, employee.Id, date.ToDateTime(new(12, 15)), [product.Id], null)));
        Assert.Empty(await db.Appointments.ToListAsync());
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
        var amount = (long)Math.Round(invoice.Total * 100m);
        var body = System.Text.Json.JsonSerializer.Serialize(new
        {
            @event = "payment.captured",
            payload = new { payment = new { entity = new { id = "pay_r", order_id = orderId, amount, currency = "INR", status = "captured" } } }
        });
        var signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(AppFixture.WebhookSecret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(async n =>
        {
            var message = new HttpRequestMessage(HttpMethod.Post, "/pay/webhook") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            message.Headers.Add("X-Razorpay-Signature", signature);
            message.Headers.Add("X-Razorpay-Event-Id", $"evt_{orderId}_{n}");
            var response = await app.Browser().SendAsync(message);
            Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }));

        Assert.Equal(before + 1, await db.Subscriptions.CountAsync(s => s.TenantId == tenantId));
    }
}
