using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class OfferTests(AppFixture app)
{
    [Fact]
    public async Task Packages_coupons_points_and_balances_work_and_refund_restores_them()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var billing = new BillingService(db, app.Clock);
        var branch = (await db.Branches.FirstAsync()).Id;
        var haircut = await db.Services.FirstAsync(s => s.Name == "Haircut");
        var customer = new Customer { FullName = "Member", Mobile = "9111111111", LoyaltyPoints = 100 };
        var plan = new MembershipPlan { Name = "3 haircuts", Price = 700, GstPercent = 18, ValidityDays = 90, ServiceId = haircut.Id, Sessions = 1 };
        var coupon = new Coupon { Code = "TENOFF", Percent = 10, ValidFrom = app.Clock.Today, ValidTo = app.Clock.Today, MaxUses = 1 };
        db.AddRange(customer, plan, coupon);
        await db.SaveChangesAsync();
        BillRequest Bill(IReadOnlyList<BillItem> items, string? code = null, int points = 0) =>
            new(Guid.NewGuid(), branch, customer.Id, null, items, 0, [], code, points);
        Task<Customer> Fresh() => db.Customers.AsNoTracking().SingleAsync(c => c.Id == customer.Id);

        var sale = await billing.CreateAsync(Bill([new(ItemKind.Membership, plan.Id, 1, null, 0)]));
        Assert.Equal(826m, sale.Total);

        var covered = await billing.CreateAsync(Bill([new(ItemKind.Service, haircut.Id, 1, null, 0)]));
        Assert.Equal(0m, covered.Total);
        var paidFor = await billing.CreateAsync(Bill([new(ItemKind.Service, haircut.Id, 1, null, 0)]));
        Assert.Equal(354m, paidFor.Total); // the one session is used up
        await Assert.ThrowsAsync<BusinessException>(() => billing.RefundAsync(sale.Id, PaymentMode.Cash));

        var points = (await Fresh()).LoyaltyPoints;
        var offer = await billing.CreateAsync(Bill([new(ItemKind.Service, haircut.Id, 1, null, 0)], "tenoff", 60));
        Assert.Equal(247.80m, offer.Total); // (300 - 30 coupon - 60 points) + 18% GST
        await Assert.ThrowsAsync<BusinessException>(() => billing.CreateAsync(Bill([new(ItemKind.Service, haircut.Id, 1, null, 0)], "TENOFF")));
        db.ChangeTracker.Clear();
        await Assert.ThrowsAsync<BusinessException>(() => billing.CollectAsync(offer.Id, PaymentMode.Cash, 1000, null));
        await billing.CollectAsync(offer.Id, PaymentMode.Cash, 247.80m, null);

        db.ChangeTracker.Clear();
        await billing.RefundAsync(offer.Id, PaymentMode.Cash);
        Assert.Equal(points, (await Fresh()).LoyaltyPoints);
        Assert.Equal(0, (await db.Coupons.AsNoTracking().SingleAsync(c => c.Id == coupon.Id)).Used);

        db.ChangeTracker.Clear();
        await billing.RefundAsync(covered.Id, PaymentMode.Cash);
        Assert.Equal(1, (await db.Memberships.AsNoTracking().SingleAsync(m => m.CustomerId == customer.Id)).SessionsLeft);
    }

    [Fact]
    public async Task Cash_register_expects_opening_plus_cash_movement()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "urban-cuts")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var cash = new CashService(db, app.Clock);
        var branch = (await db.Branches.FirstAsync()).Id;
        await cash.OpenAsync(branch, 1000);
        await cash.EntryAsync(branch, -200, "Bank deposit");
        db.Add(new Expense { BranchId = branch, Date = app.Clock.Today, Category = "Tea", Amount = 50, Mode = PaymentMode.Cash });
        await db.SaveChangesAsync();
        var position = await cash.PositionAsync(branch, app.Clock.Today);
        Assert.Equal(750m + position.Sales - position.Salaries - position.Suppliers, position.Expected);
        await cash.CloseAsync(branch, position.Expected, null);
        await Assert.ThrowsAsync<BusinessException>(() => cash.EntryAsync(branch, 10, "late"));
    }
}
