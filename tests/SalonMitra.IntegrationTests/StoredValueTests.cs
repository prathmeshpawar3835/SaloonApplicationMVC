using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class StoredValueTests(AppFixture app)
{
    private record Salon(int TenantId, int BranchId, int CustomerId, int ProductId);

    private async Task<Salon> ArrangeAsync()
    {
        var slug = "g-" + Guid.NewGuid().ToString("N")[..10];
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", $"owner@{slug}.test", app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        (await db.Tenants.SingleAsync(t => t.Id == tenantId)).PricesIncludeTax = false;
        var branch = await db.Branches.SingleAsync();
        var customer = new Customer { FullName = "Meena", Mobile = "9000000002" };
        var product = new Product { Name = "Serum", SellingPrice = 100, GstPercent = 0 };
        db.AddRange(customer, product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = branch.Id, ProductId = product.Id, Quantity = 100 });
        await db.SaveChangesAsync();
        return new(tenantId, branch.Id, customer.Id, product.Id);
    }

    private AppDbContext Db(Salon s) => app.Db(new FakeTenant(s.TenantId, s.BranchId));
    private StoredValueService Stored(AppDbContext db) => new(db, app.Clock);

    private async Task<Invoice> BillAsync(AppDbContext db, Salon s, decimal quantity, params BillPayment[] pay) =>
        await new BillingService(db, app.Clock).CreateAsync(new BillRequest(Guid.NewGuid(), s.BranchId, s.CustomerId, null,
            [new BillItem(ItemKind.Product, s.ProductId, quantity, null, 0)], 0, pay));

    [Fact]
    public async Task A_gift_card_pays_part_of_a_bill_and_the_rest_is_paid_in_cash()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var card = await Stored(db).SellAsync(s.BranchId, 500, PaymentMode.Cash, "Meena", null, null, null, null);
        Assert.Matches("^GC[A-Z2-9]{10}$", card.Code);

        var invoice = await BillAsync(db, s, 3, new BillPayment(PaymentMode.GiftCard, 200, card.Code.ToLowerInvariant()), new BillPayment(PaymentMode.Cash, 100, null));
        Assert.Equal(300m, invoice.Paid);
        await using var check = Db(s);
        Assert.Equal(300m, (await check.GiftCards.SingleAsync(c => c.Id == card.Id)).Balance);
        Assert.Equal(-200m, await check.GiftCardEntries.Where(e => e.Kind == GiftCardKind.Redeemed).SumAsync(e => e.Amount));
    }

    [Fact]
    public async Task A_card_cannot_be_overspent_expired_cancelled_or_unknown()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        var card = await Stored(db).SellAsync(s.BranchId, 100, PaymentMode.Upi, null, null, null, null, null);
        var tooMuch = await Assert.ThrowsAsync<BusinessException>(() => BillAsync(db, s, 2, new BillPayment(PaymentMode.GiftCard, 200, card.Code)));
        Assert.Contains("holds only", tooMuch.Message);
        await Assert.ThrowsAsync<BusinessException>(() => BillAsync(Db(s), s, 1, new BillPayment(PaymentMode.GiftCard, 100, "GCNOSUCHCODE")));

        await using var other = Db(s);
        var old = await Stored(other).SellAsync(s.BranchId, 100, PaymentMode.Cash, null, null, null, app.Clock.Today.AddDays(5), null);
        (await other.GiftCards.SingleAsync(c => c.Id == old.Id)).ExpiresOn = app.Clock.Today.AddDays(-1);
        await other.SaveChangesAsync();
        var expired = await Assert.ThrowsAsync<BusinessException>(() => BillAsync(Db(s), s, 1, new BillPayment(PaymentMode.GiftCard, 100, old.Code)));
        Assert.Contains("expired", expired.Message);

        await Stored(Db(s)).CancelCardAsync(card.Id);
        await Assert.ThrowsAsync<BusinessException>(() => BillAsync(Db(s), s, 1, new BillPayment(PaymentMode.GiftCard, 100, card.Code)));
        Assert.Equal(0m, (await Db(s).GiftCards.SingleAsync(c => c.Id == card.Id)).Balance);
    }

    [Fact]
    public async Task Two_tills_cannot_spend_the_same_card_twice()
    {
        var s = await ArrangeAsync();
        var card = await Stored(Db(s)).SellAsync(s.BranchId, 100, PaymentMode.Cash, null, null, null, null, null);
        async Task<bool> TryAsync()
        {
            try { await using var db = Db(s); await BillAsync(db, s, 1, new BillPayment(PaymentMode.GiftCard, 100, card.Code)); return true; }
            catch (BusinessException) { return false; }
        }
        var results = await Task.WhenAll(TryAsync(), TryAsync(), TryAsync());
        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(0m, (await Db(s).GiftCards.SingleAsync(c => c.Id == card.Id)).Balance);
    }

    [Fact]
    public async Task Wallet_top_up_spend_and_refund_back_to_wallet()
    {
        var s = await ArrangeAsync();
        await using var db = Db(s);
        await Stored(db).TopUpAsync(s.CustomerId, s.BranchId, 500, PaymentMode.Cash, null);
        Assert.Equal(500m, await StoredValueService.WalletBalanceAsync(db, s.CustomerId));

        var invoice = await BillAsync(Db(s), s, 3, new BillPayment(PaymentMode.Wallet, 300, null));
        Assert.Equal(200m, await StoredValueService.WalletBalanceAsync(Db(s), s.CustomerId));
        await Assert.ThrowsAsync<BusinessException>(() => BillAsync(Db(s), s, 3, new BillPayment(PaymentMode.Wallet, 300, null)));

        await new BillingService(Db(s), app.Clock).RefundAsync(invoice.Id, PaymentMode.Wallet);
        Assert.Equal(500m, await StoredValueService.WalletBalanceAsync(Db(s), s.CustomerId));
    }

    [Fact]
    public async Task Cancelling_a_bill_gives_gift_card_money_back_to_the_same_card()
    {
        var s = await ArrangeAsync();
        var card = await Stored(Db(s)).SellAsync(s.BranchId, 300, PaymentMode.Cash, null, null, null, null, null);
        var invoice = await BillAsync(Db(s), s, 3, new BillPayment(PaymentMode.GiftCard, 300, card.Code));
        Assert.Equal(0m, (await Db(s).GiftCards.SingleAsync(c => c.Id == card.Id)).Balance);
        await new BillingService(Db(s), app.Clock).CancelAsync(invoice.Id);
        Assert.Equal(300m, (await Db(s).GiftCards.SingleAsync(c => c.Id == card.Id)).Balance);

        var bill2 = await BillAsync(Db(s), s, 3, new BillPayment(PaymentMode.GiftCard, 300, card.Code));
        await Assert.ThrowsAsync<BusinessException>(() => new BillingService(Db(s), app.Clock).RefundAsync(bill2.Id, PaymentMode.GiftCard));
    }

    [Fact]
    public async Task Moving_a_card_to_a_wallet_and_the_cash_register_and_money_only_places()
    {
        var s = await ArrangeAsync();
        var card = await Stored(Db(s)).SellAsync(s.BranchId, 400, PaymentMode.Cash, null, null, null, null, null);
        await Stored(Db(s)).TopUpAsync(s.CustomerId, s.BranchId, 100, PaymentMode.Cash, null);
        await Stored(Db(s)).TopUpAsync(s.CustomerId, s.BranchId, 50, PaymentMode.Upi, null);
        var position = await new CashService(Db(s), app.Clock).PositionAsync(s.BranchId, app.Clock.Today);
        Assert.Equal(500m, position.Sales); // gift card and the cash top-up, not the UPI one

        await Stored(Db(s)).MoveToWalletAsync(card.Code, s.CustomerId);
        Assert.Equal(550m, await StoredValueService.WalletBalanceAsync(Db(s), s.CustomerId));
        await Assert.ThrowsAsync<BusinessException>(() => Stored(Db(s)).MoveToWalletAsync(card.Code, s.CustomerId));
        await Assert.ThrowsAsync<BusinessException>(() => Stored(Db(s)).TopUpAsync(s.CustomerId, s.BranchId, 10, PaymentMode.Wallet, null));
        await Assert.ThrowsAsync<BusinessException>(() => new LedgerService(Db(s), app.Clock).ReceiveAsync(s.CustomerId, PaymentMode.GiftCard, 10, null));
    }

    [Fact]
    public async Task One_salon_cannot_use_another_salons_card_or_wallet()
    {
        var a = await ArrangeAsync();
        var b = await ArrangeAsync();
        var card = await Stored(Db(a)).SellAsync(a.BranchId, 100, PaymentMode.Cash, null, null, null, null, null);
        await Assert.ThrowsAsync<BusinessException>(() => BillAsync(Db(b), b, 1, new BillPayment(PaymentMode.GiftCard, 100, card.Code)));
        await Assert.ThrowsAsync<BusinessException>(() => Stored(Db(b)).LookupAsync(card.Code));
        await Stored(Db(a)).TopUpAsync(a.CustomerId, a.BranchId, 100, PaymentMode.Cash, null);
        Assert.Equal(0m, await StoredValueService.WalletBalanceAsync(Db(b), b.CustomerId));
    }
}
