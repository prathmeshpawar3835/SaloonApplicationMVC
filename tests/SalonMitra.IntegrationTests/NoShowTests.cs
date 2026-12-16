using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class NoShowTests(AppFixture app)
{
    private record Ctx(int TenantId, int BranchId, int EmployeeId, int ServiceId);

    private async Task<Ctx> ArrangeAsync()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var id = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(id));
        var branch = (await db.Branches.FirstAsync()).Id;
        return new(id, branch, (await db.Employees.FirstAsync(e => e.BranchId == branch && e.IsActive)).Id, (await db.Services.FirstAsync(s => s.Name == "Haircut")).Id);
    }

    private AppDbContext Db(Ctx c) => app.Db(new FakeTenant(c.TenantId));

    private async Task WithFeeAsync(Ctx c, decimal fee, bool lateCancel, Func<Task> test)
    {
        await using (var db = Db(c)) { var t = await db.Tenants.SingleAsync(x => x.Id == c.TenantId); (t.NoShowFee, t.ChargeLateCancel) = (fee, lateCancel); await db.SaveChangesAsync(); }
        try { await test(); }
        finally { await using var db = Db(c); var t = await db.Tenants.SingleAsync(x => x.Id == c.TenantId); (t.NoShowFee, t.ChargeLateCancel) = (0, false); await db.SaveChangesAsync(); }
    }

    private async Task<(int CustomerId, int AppointmentId)> BookingAsync(Ctx c, int daysAhead, int hour)
    {
        await using var db = Db(c);
        var customer = new Customer { FullName = "Late Lata", Mobile = "9" + Random.Shared.Next(100000000, 999999999) };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        var a = await new AppointmentService(db, app.Clock).BookAsync(new BookingRequest(c.BranchId, customer.Id, c.EmployeeId, app.Clock.Now.Date.AddDays(daysAhead).AddHours(hour), [c.ServiceId], null));
        return (customer.Id, a.Id);
    }

    private NoShowService NoShow(AppDbContext db) => new(db, app.Clock, new CashService(db, app.Clock));

    [Fact]
    public async Task A_deposit_covers_the_fee_and_the_extra_goes_to_the_wallet()
    {
        var c = await ArrangeAsync();
        await WithFeeAsync(c, 200, false, async () =>
        {
            var (customer, appointment) = await BookingAsync(c, 150, 11);
            await NoShow(Db(c)).TakeDepositAsync(appointment, 300, PaymentMode.Upi);
            await new AppointmentService(Db(c), app.Clock).SetStatusAsync(appointment, AppointmentStatus.NoShow);

            await using var check = Db(c);
            var fee = await check.NoShowFees.SingleAsync(f => f.AppointmentId == appointment);
            Assert.Equal((200m, 200m, 0m, 100m), (fee.Amount, fee.FromDeposit, fee.Owed, fee.DepositToWallet));
            Assert.Equal(100m, await StoredValueService.WalletBalanceAsync(check, customer));
            Assert.Equal(0m, await LedgerService.DuesAsync(check, customer));
            Assert.Equal(0m, (await check.Appointments.SingleAsync(a => a.Id == appointment)).AdvancePaid);
        });
    }

    [Fact]
    public async Task With_no_deposit_the_wallet_pays_first_then_the_rest_is_owed_and_a_waiver_undoes_it()
    {
        var c = await ArrangeAsync();
        await WithFeeAsync(c, 200, false, async () =>
        {
            var (customer, appointment) = await BookingAsync(c, 151, 11);
            await new StoredValueService(Db(c), app.Clock).TopUpAsync(customer, c.BranchId, 50, PaymentMode.Upi, null);
            await new AppointmentService(Db(c), app.Clock).SetStatusAsync(appointment, AppointmentStatus.NoShow);

            await using var check = Db(c);
            var fee = await check.NoShowFees.SingleAsync(f => f.AppointmentId == appointment);
            Assert.Equal((0m, 50m, 150m), (fee.FromDeposit, fee.FromWallet, fee.Owed));
            Assert.Equal(0m, await StoredValueService.WalletBalanceAsync(check, customer));
            Assert.Equal(150m, await LedgerService.DuesAsync(check, customer));
            Assert.Contains((await new LedgerService(check, app.Clock).StatementAsync(customer)).Lines, l => l.Description.Contains("No-show fee"));

            await NoShow(Db(c)).WaiveAsync(fee.Id, "regular customer");
            await using var after = Db(c);
            Assert.Equal(50m, await StoredValueService.WalletBalanceAsync(after, customer));
            Assert.Equal(0m, await LedgerService.DuesAsync(after, customer));
            await Assert.ThrowsAsync<BusinessException>(() => NoShow(Db(c)).WaiveAsync(fee.Id, null));
        });
    }

    [Fact]
    public async Task Late_cancellation_is_charged_only_when_switched_on_and_never_twice()
    {
        var c = await ArrangeAsync();
        // A booking in an hour is inside the 2-hour notice period; a far-off one is not.
        var near = await BookingNearAsync(c);
        await WithFeeAsync(c, 100, false, async () =>
        {
            await new AppointmentService(Db(c), app.Clock).SetStatusAsync(near.AppointmentId, AppointmentStatus.Cancelled);
            Assert.Empty(await Db(c).NoShowFees.Where(f => f.AppointmentId == near.AppointmentId).ToListAsync());
        });
        var (_, far) = await BookingAsync(c, 152, 11);
        var near2 = await BookingNearAsync(c);
        await WithFeeAsync(c, 100, true, async () =>
        {
            await new AppointmentService(Db(c), app.Clock).SetStatusAsync(far, AppointmentStatus.Cancelled);
            Assert.Empty(await Db(c).NoShowFees.Where(f => f.AppointmentId == far).ToListAsync());
            await new AppointmentService(Db(c), app.Clock).SetStatusAsync(near2.AppointmentId, AppointmentStatus.Cancelled);
            Assert.Equal(100m, (await Db(c).NoShowFees.SingleAsync(f => f.AppointmentId == near2.AppointmentId)).Amount);
            Assert.Null(await NoShow(Db(c)).ChargeIfDueAsync(await Db(c).Appointments.SingleAsync(a => a.Id == near2.AppointmentId)));
            Assert.Equal(1, await Db(c).NoShowFees.CountAsync(f => f.AppointmentId == near2.AppointmentId));
        });
    }

    private async Task<(int CustomerId, int AppointmentId)> BookingNearAsync(Ctx c)
    {
        await using var db = Db(c);
        var customer = new Customer { FullName = "Last Minute", Mobile = "9" + Random.Shared.Next(100000000, 999999999) };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        // Inserted directly: the booking rules would not allow a slot an hour from now at any hour of the day.
        var start = app.Clock.UtcNow.AddHours(1);
        var appointment = new Appointment { BranchId = c.BranchId, CustomerId = customer.Id, EmployeeId = c.EmployeeId, StartUtc = start, EndUtc = start.AddMinutes(30), Status = AppointmentStatus.Confirmed };
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return (customer.Id, appointment.Id);
    }

    [Fact]
    public async Task Deposits_are_refused_for_bad_amounts_stored_value_modes_and_finished_bookings()
    {
        var c = await ArrangeAsync();
        var (_, appointment) = await BookingAsync(c, 153, 11);
        await Assert.ThrowsAsync<BusinessException>(() => NoShow(Db(c)).TakeDepositAsync(appointment, 0, PaymentMode.Cash));
        await Assert.ThrowsAsync<BusinessException>(() => NoShow(Db(c)).TakeDepositAsync(appointment, 10.123m, PaymentMode.Cash));
        await Assert.ThrowsAsync<BusinessException>(() => NoShow(Db(c)).TakeDepositAsync(appointment, 10, PaymentMode.GiftCard));
        await new AppointmentService(Db(c), app.Clock).SetStatusAsync(appointment, AppointmentStatus.Cancelled);
        await Assert.ThrowsAsync<BusinessException>(() => NoShow(Db(c)).TakeDepositAsync(appointment, 10, PaymentMode.Upi));
    }
}
