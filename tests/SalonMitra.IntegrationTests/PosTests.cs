using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class PosTests(AppFixture app)
{
    private record Salon(int TenantId, int BranchId, int CustomerId, int ProductId, string Email);

    /// <summary>A salon of its own with a product in stock at ₹100 plus 18% tax.</summary>
    private async Task<Salon> ArrangeAsync()
    {
        var slug = "p-" + Guid.NewGuid().ToString("N")[..10];
        var email = $"owner@{slug}.test";
        using var scope = app.Services.CreateScope();
        await using var platform = app.Db(new FakeTenant(null));
        var plan = await platform.Plans.SingleAsync(p => p.Code == "GROWTH");
        await scope.ServiceProvider.GetRequiredService<OnboardingService>()
            .RegisterAsync(new NewSalon(slug, slug, "Owner", email, app.Password, "Main", plan.Id, false));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;

        await using var db = app.Db(new FakeTenant(tenantId));
        var tenant = await db.Tenants.SingleAsync(t => t.Id == tenantId);
        tenant.PricesIncludeTax = false;
        var branch = await db.Branches.SingleAsync();
        var customer = new Customer { FullName = "Buyer", Mobile = "9000000001" };
        var product = new Product { Name = "Serum", SellingPrice = 100, GstPercent = 18 };
        db.AddRange(customer, product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = branch.Id, ProductId = product.Id, Quantity = 10 });
        await db.SaveChangesAsync();
        return new(tenantId, branch.Id, customer.Id, product.Id, email);
    }

    private BillingService Billing(AppDbContext db) => new(db, app.Clock);

    private static BillRequest Bill(Salon s, decimal quantity, decimal paid) => new(Guid.NewGuid(), s.BranchId, s.CustomerId, null,
        [new BillItem(ItemKind.Product, s.ProductId, quantity, null, 0)], 0, paid > 0 ? [new BillPayment(PaymentMode.Cash, paid, null)] : []);

    private static Task<decimal> StockAsync(AppDbContext db, Salon s) =>
        db.Stocks.AsNoTracking().Where(x => x.ProductId == s.ProductId).Select(x => x.Quantity).SingleAsync();

    [Fact]
    public async Task Percent_discount_and_other_state_tax()
    {
        var s = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(s.TenantId));

        var invoice = await Billing(db).CreateAsync(Bill(s, 2, 0) with { DiscountPercent = 10, InterState = true });

        Assert.Equal(180m, invoice.Taxable);
        Assert.Equal(32.40m, invoice.Igst);
        Assert.Equal(0m, invoice.Cgst + invoice.Sgst);
        Assert.Equal(212.40m, invoice.Total);
    }

    [Fact]
    public async Task Credit_note_returns_stock_and_only_money_no_longer_owed()
    {
        var s = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(s.TenantId));
        var invoice = await Billing(db).CreateAsync(Bill(s, 3, 200)); // total 354, 154 still owed
        var line = invoice.Lines.Single().Id;

        var first = await Billing(db).CreditAsync(invoice.Id, [new CreditItem(line, 1)], "Damaged", PaymentMode.Cash, true);
        Assert.Equal(118m, first.Total);
        Assert.Equal(0m, first.MoneyReturned); // it only reduces what was owed

        var second = await Billing(db).CreditAsync(invoice.Id, [new CreditItem(line, 2)], "Changed mind", PaymentMode.Cash, true);
        Assert.Equal(200m, second.MoneyReturned);
        await Assert.ThrowsAsync<BusinessException>(() => Billing(db).CreditAsync(invoice.Id, [new CreditItem(line, 1)], "Again", PaymentMode.Cash, true));
        await Assert.ThrowsAsync<BusinessException>(() => Billing(db).RefundAsync(invoice.Id, PaymentMode.Cash));

        var saved = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id);
        Assert.Equal((354m, 0m, 0m), (saved.Credited, saved.Paid, saved.Balance));
        Assert.Equal(10m, await StockAsync(db, s));
    }

    [Fact]
    public async Task Cancelling_returns_money_the_way_it_came()
    {
        var s = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(s.TenantId));
        var invoice = await Billing(db).CreateAsync(Bill(s, 1, 118));

        await Billing(db).CancelAsync(invoice.Id);

        Assert.Equal(InvoiceStatus.Cancelled, (await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == invoice.Id)).Status);
        Assert.Equal(0m, await db.Payments.Where(p => p.InvoiceId == invoice.Id && p.Mode == PaymentMode.Cash).SumAsync(p => p.Amount));
        Assert.Equal(10m, await StockAsync(db, s));
    }

    [Fact]
    public async Task Held_bill_is_resumed_shared_and_removed_when_saved()
    {
        var s = await ArrangeAsync();
        var owner = await app.SignInAsync(s.Email, "Owner");
        await using var db = app.Db(new FakeTenant(s.TenantId));
        var token = await AppFixture.TokenAsync(owner, "/Billing");
        (string, string)[] bill =
        [
            ("__RequestVerificationToken", token), ("RequestId", Guid.NewGuid().ToString()), ("BranchId", s.BranchId.ToString()),
            ("CustomerId", s.CustomerId.ToString()), ("Items[0].Kind", "Product"), ("Items[0].ItemId", s.ProductId.ToString()),
            ("Items[0].Quantity", "2"), ("Items[0].Discount", "0")
        ];

        Assert.Equal(HttpStatusCode.Redirect, (await owner.PostAsync("/Billing/Hold", AppFixture.Form(bill))).StatusCode);
        var held = await db.HeldBills.SingleAsync();
        Assert.Contains("data-resume=\"{", await owner.GetStringAsync($"/Billing?heldId={held.Id}"));
        Assert.Equal(10m, await StockAsync(db, s));

        Assert.Equal(HttpStatusCode.Redirect, (await owner.PostAsync("/Billing/Create", AppFixture.Form([.. bill, ("HeldId", held.Id.ToString())]))).StatusCode);
        Assert.Equal(0, await db.HeldBills.CountAsync());

        var invoice = await db.Invoices.AsNoTracking().SingleAsync();
        foreach (var url in new[] { $"/Billing/Invoice/{invoice.Id}", $"/Billing/Invoice/{invoice.Id}?layout=thermal" })
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(url)).StatusCode);
        foreach (var url in new[] { $"/Billing/Pdf/{invoice.Id}?layout=a4", $"/Billing/Pdf/{invoice.Id}?layout=thermal", $"/receipt/{invoice.ShareToken:N}" })
        {
            var response = await owner.GetAsync(url);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        }
        var visitor = app.Browser();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/receipt/{invoice.ShareToken:N}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/receipt/{Guid.NewGuid():N}")).StatusCode);
    }
}
