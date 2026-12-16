using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class CrmInventoryTests(AppFixture app)
{
    private async Task<(int TenantId, int BranchId)> NewSalonAsync()
    {
        var slug = "c-" + Guid.NewGuid().ToString("N")[..10];
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", $"owner@{slug}.test", app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        return (tenantId, (await db.Branches.SingleAsync()).Id);
    }

    private static BillRequest Bill(int branchId, int? customerId, decimal cash, params BillItem[] items) =>
        new(Guid.NewGuid(), branchId, customerId, null, items, 0, cash > 0 ? [new BillPayment(PaymentMode.Cash, cash, null)] : []);

    [Fact]
    public async Task Points_and_referral_rewards_are_recorded_once_and_undone_by_a_refund()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        (salon.PointsPer100, salon.ReferralPoints, salon.ReferredPoints) = (2, 50, 20);
        var cut = new SalonService { Name = "Cut", Price = 500, DurationMinutes = 30, GstPercent = 0, BonusPoints = 3 };
        var friend = new Customer { FullName = "Meera", Mobile = "9000000001" };
        db.AddRange(cut, friend);
        await db.SaveChangesAsync();
        var fresh = new Customer { FullName = "Nila", Mobile = "9000000002", ReferredById = friend.Id };
        db.Customers.Add(fresh);
        await db.SaveChangesAsync();
        var billing = new BillingService(db, app.Clock);

        var first = await billing.CreateAsync(Bill(branchId, fresh.Id, 500, new BillItem(ItemKind.Service, cut.Id, 1, null, 0)));
        await billing.CreateAsync(Bill(branchId, fresh.Id, 500, new BillItem(ItemKind.Service, cut.Id, 1, null, 0)));

        async Task<int[]> Balances() => [(await db.Customers.AsNoTracking().SingleAsync(c => c.Id == friend.Id)).LoyaltyPoints,
            (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == fresh.Id)).LoyaltyPoints];
        Assert.Equal(new[] { 50, 13 + 13 + 20 }, await Balances());

        await billing.RefundAsync(first.Id, PaymentMode.Cash);
        Assert.Equal(new[] { 0, 13 }, await Balances());
        Assert.Equal(13, await db.LoyaltyTransactions.Where(t => t.CustomerId == fresh.Id).SumAsync(t => t.Points));
    }

    [Fact]
    public async Task A_branch_has_its_own_price_and_may_not_offer_a_service()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var spa = new SalonService { Name = "Spa", Price = 1000, DurationMinutes = 30, GstPercent = 0, DiscountPercent = 10 };
        var colour = new SalonService { Name = "Colour", Price = 900, DurationMinutes = 30, GstPercent = 0 };
        db.AddRange(spa, colour);
        await db.SaveChangesAsync();
        db.ServiceBranches.AddRange(new ServiceBranch { BranchId = branchId, ServiceId = spa.Id, Price = 800 },
            new ServiceBranch { BranchId = branchId, ServiceId = colour.Id, Available = false });
        await db.SaveChangesAsync();
        var billing = new BillingService(db, app.Clock);

        var invoice = await billing.CreateAsync(Bill(branchId, null, 720, new BillItem(ItemKind.Service, spa.Id, 1, null, 0)));
        Assert.Equal((800m, 720m), (invoice.SubTotal, invoice.Total));
        await Assert.ThrowsAsync<BusinessException>(() => billing.CreateAsync(Bill(branchId, null, 900, new BillItem(ItemKind.Service, colour.Id, 1, null, 0))));
    }

    [Fact]
    public async Task Combo_uses_its_parts_materials_and_a_count_corrects_stock()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var cream = new Product { Name = "Cream", Sku = "CR", Unit = "ml", ContentPerUnit = 100, PurchasePrice = 200 };
        var facial = new SalonService { Name = "Facial", Price = 500, DurationMinutes = 30, GstPercent = 0 };
        db.AddRange(cream, facial);
        await db.SaveChangesAsync();
        var combo = new SalonService { Name = "Glow combo", Price = 900, DurationMinutes = 60, GstPercent = 0, ComboServiceIds = facial.Id.ToString() };
        var staff = new Employee { BranchId = branchId, FullName = "Asha", Designation = "Beautician" };
        db.AddRange(combo, staff);
        db.ServiceMaterials.Add(new ServiceMaterial { ServiceId = facial.Id, ProductId = cream.Id, Amount = 25 });
        db.Stocks.Add(new BranchStock { BranchId = branchId, ProductId = cream.Id, Quantity = 2 });
        await db.SaveChangesAsync();

        await new BillingService(db, app.Clock).CreateAsync(Bill(branchId, null, 900, new BillItem(ItemKind.Service, combo.Id, 1, staff.Id, 0)));
        var used = await db.StockMovements.AsNoTracking().SingleAsync();
        Assert.Equal((-0.25m, (int?)combo.Id, (int?)staff.Id), (used.Quantity, used.ServiceId, used.EmployeeId));

        var stock = new PurchaseService(db, app.Clock);
        await stock.ConsumeAsync(branchId, cream.Id, 0.25m, true, facial.Id, staff.Id, "Spilt");
        Assert.Equal(1, await stock.CountAsync(branchId, new Dictionary<int, decimal> { [cream.Id] = 1.2m }));
        Assert.Equal(1.2m, (await db.Stocks.AsNoTracking().SingleAsync()).Quantity);
        await Assert.ThrowsAsync<BusinessException>(() => stock.ConsumeAsync(branchId, cream.Id, 5, false, null, null, null));
    }

    [Fact]
    public async Task Import_skips_known_numbers_and_merging_keeps_the_history()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        using var scope = app.Services.CreateScope();
        var customers = new CustomerService(db, new SubscriptionService(db, app.Clock));
        ImportRow Row(string name, string mobile) => new(name, mobile, null, null, null, null, null, null, true);

        var result = await customers.ImportAsync([Row("Kiran", "9111111111"), Row("Kiran", "9222222222"), Row("Again", "9111111111"), Row("", "12")]);
        Assert.Equal((2, 1, 1), (result.Added, result.Skipped, result.Problems.Count));

        var two = await db.Customers.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        var cut = new SalonService { Name = "Cut", Price = 500, DurationMinutes = 30, GstPercent = 0 };
        db.Services.Add(cut);
        await db.SaveChangesAsync();
        await new BillingService(db, app.Clock).CreateAsync(Bill(branchId, two[1].Id, 500, new BillItem(ItemKind.Service, cut.Id, 1, null, 0)));

        Assert.Single(await customers.DuplicatesAsync());
        await customers.MergeAsync(two[0].Id, two[1].Id);
        var kept = await db.Customers.AsNoTracking().SingleAsync();
        Assert.Equal((two[0].Id, 5), (kept.Id, kept.LoyaltyPoints));
        Assert.Equal(kept.Id, (await db.Invoices.AsNoTracking().SingleAsync()).CustomerId);
    }

    [Fact]
    public async Task Buying_a_running_membership_again_extends_it()
    {
        var (tenantId, branchId) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var plan = new MembershipPlan { Name = "Gold", Price = 1000, ValidityDays = 30, DiscountPercent = 10 };
        var customer = new Customer { FullName = "Dev", Mobile = "9333333333" };
        db.AddRange(plan, customer);
        await db.SaveChangesAsync();
        var billing = new BillingService(db, app.Clock);
        var item = new BillItem(ItemKind.Membership, plan.Id, 1, null, 0);

        await billing.CreateAsync(Bill(branchId, customer.Id, 1000, item));
        await billing.CreateAsync(Bill(branchId, customer.Id, 1000, item));

        var terms = await db.Memberships.AsNoTracking().OrderBy(m => m.Id).ToListAsync();
        Assert.Equal(terms[0].EndsOn.AddDays(1), terms[1].StartsOn);
    }

    [Fact]
    public async Task Birthday_points_are_given_once_and_old_points_expire()
    {
        var (tenantId, _) = await NewSalonAsync();
        await using var db = app.Db(new FakeTenant(tenantId));
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        (salon.BirthdayPoints, salon.PointExpiryMonths) = (25, 1);
        var customer = new Customer { FullName = "Isha", Mobile = "9444444444", DateOfBirth = app.Clock.Today.AddYears(-30), LoyaltyPoints = 40 };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        db.LoyaltyTransactions.Add(new LoyaltyTransaction { CustomerId = customer.Id, Points = 40, Reason = "Old visit" });
        await db.SaveChangesAsync();
        await db.LoyaltyTransactions.ExecuteUpdateAsync(u => u.SetProperty(t => t.CreatedDate, DateTime.UtcNow.AddMonths(-3)));

        using var scope = app.Services.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<MessageQueue>();
        await queue.RunCustomerDayAsync();
        await queue.RunCustomerDayAsync();

        Assert.Equal(25, (await db.Customers.AsNoTracking().SingleAsync()).LoyaltyPoints);
    }

    [Fact]
    public void Barcode_is_drawn_only_for_text_it_can_hold()
    {
        Assert.StartsWith("<svg", Barcode.Code128("SKU-001"));
        Assert.Null(Barcode.Code128("शैम्पू"));
    }
}
