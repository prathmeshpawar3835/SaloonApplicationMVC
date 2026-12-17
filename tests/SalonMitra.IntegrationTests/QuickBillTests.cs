using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

/// <summary>Quick billing: a customer typed at the counter is found or created with the bill, and nothing about them is required.</summary>
[Collection("app")]
public class QuickBillTests(AppFixture app)
{
    private async Task<int> TenantAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        return (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
    }

    private static string Phone() => "7" + Random.Shared.NextInt64(100000000, 999999999);

    private async Task<Invoice> BillAsync(int tenant, string? name, string? mobile, Guid? request = null, int? customerId = null)
    {
        await using var db = app.Db(new FakeTenant(tenant));
        var branch = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var service = await db.Services.OrderBy(s => s.Id).FirstAsync(s => s.IsActive);
        return await new BillingService(db, app.Clock).CreateAsync(new BillRequest(request ?? Guid.NewGuid(), branch.Id, customerId, null,
            [new BillItem(ItemKind.Service, service.Id, 1, null, 0)], 0, [], NewName: name, NewMobile: mobile));
    }

    private async Task<Invoice> WalkInAsync(int tenant)
    {
        await using var db = app.Db(new FakeTenant(tenant));
        var branch = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var service = await db.Services.OrderBy(s => s.Id).FirstAsync(s => s.IsActive);
        var billing = new BillingService(db, app.Clock);
        var items = new[] { new BillItem(ItemKind.Service, service.Id, 1, null, 0) };
        var total = (await billing.PreviewAsync(new BillRequest(Guid.NewGuid(), branch.Id, null, null, items, 0, []))).Total;
        return await billing.CreateAsync(new BillRequest(Guid.NewGuid(), branch.Id, null, null, items, 0, [new BillPayment(PaymentMode.Cash, total, null)]));
    }

    [Fact]
    public async Task A_new_name_and_mobile_creates_the_customer_with_the_bill_and_the_same_mobile_is_reused()
    {
        var tenant = await TenantAsync("glow-studio");
        var mobile = Phone();
        var first = await BillAsync(tenant, "Counter Person", mobile);
        var second = await BillAsync(tenant, "Typed Differently", " " + mobile[..5] + " " + mobile[5..]);
        Assert.NotNull(first.CustomerId);
        Assert.Equal(first.CustomerId, second.CustomerId);
        await using var db = app.Db(new FakeTenant(tenant));
        Assert.Equal(1, await db.Customers.CountAsync(c => c.Mobile == mobile));
        Assert.Equal("Counter Person", (await db.Customers.SingleAsync(c => c.Id == first.CustomerId)).FullName);
    }

    [Fact]
    public async Task Nothing_is_required_a_mobile_alone_a_name_alone_or_neither()
    {
        var tenant = await TenantAsync("glow-studio");
        var onlyMobile = await BillAsync(tenant, null, Phone());
        var nameOnlyOne = await BillAsync(tenant, "No Number One", null);
        var nameOnlyTwo = await BillAsync(tenant, "No Number Two", "");
        var walkIn = await WalkInAsync(tenant);

        await using var db = app.Db(new FakeTenant(tenant));
        Assert.Equal("Walk-in customer", (await db.Customers.SingleAsync(c => c.Id == onlyMobile.CustomerId)).FullName);
        Assert.NotEqual(nameOnlyOne.CustomerId, nameOnlyTwo.CustomerId);
        Assert.All(await db.Customers.Where(c => c.Id == nameOnlyOne.CustomerId || c.Id == nameOnlyTwo.CustomerId).ToListAsync(), c => Assert.True(CustomerService.NoMobile(c.Mobile)));
        Assert.Null(walkIn.CustomerId);
    }

    [Fact]
    public async Task A_bill_sent_twice_makes_one_bill_and_one_customer()
    {
        var tenant = await TenantAsync("glow-studio");
        var request = Guid.NewGuid();
        var mobile = Phone();
        var a = await BillAsync(tenant, "Double Tap", mobile, request);
        var b = await BillAsync(tenant, "Double Tap", mobile, request);
        Assert.Equal(a.Id, b.Id);
        await using var db = app.Db(new FakeTenant(tenant));
        Assert.Equal(1, await db.Customers.CountAsync(c => c.Mobile == mobile));
    }

    [Fact]
    public async Task A_mobile_that_is_not_a_number_is_refused_instead_of_guessed_and_a_chosen_customer_wins()
    {
        var tenant = await TenantAsync("glow-studio");
        await Assert.ThrowsAsync<BusinessException>(() => BillAsync(tenant, "Typo", "12ab"));
        await using var db = app.Db(new FakeTenant(tenant));
        var chosen = new Customer { FullName = "Chosen " + Guid.NewGuid().ToString("N")[..5], Mobile = Phone() };
        db.Customers.Add(chosen);
        await db.SaveChangesAsync();
        var bill = await BillAsync(tenant, "Ignored Name", Phone(), customerId: chosen.Id);
        Assert.Equal(chosen.Id, bill.CustomerId);
    }

    [Fact]
    public async Task One_salon_never_finds_or_reuses_another_salons_customer()
    {
        var glow = await TenantAsync("glow-studio");
        var urban = await TenantAsync("urban-cuts");
        var mobile = Phone();
        var inGlow = await BillAsync(glow, "Shared Number", mobile);
        // Only a customer is made in the other salon (no bill), so that salon's own bill-count tests are not disturbed.
        await using var db = app.Db(new FakeTenant(urban));
        var inUrban = await CustomerService.QuickAsync(db, new SubscriptionService(db, app.Clock), urban, "Shared Number", mobile);
        Assert.NotEqual(inGlow.CustomerId, inUrban.Id);
    }
}
