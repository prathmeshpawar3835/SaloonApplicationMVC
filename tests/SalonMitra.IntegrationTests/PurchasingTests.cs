using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class PurchasingTests(AppFixture app)
{
    [Fact]
    public async Task Receiving_posts_stock_once_and_services_consume_materials()
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenantId = (await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio")).Id;
        await using var db = app.Db(new FakeTenant(tenantId));
        var purchases = new PurchaseService(db, app.Clock);
        var branch = (await db.Branches.FirstAsync()).Id;
        var cream = new Product { Name = "Facial cream", Sku = $"CR-{Guid.NewGuid():N}"[..20], Unit = "ml", ContentPerUnit = 500, SellingPrice = 900 };
        var supplier = new Supplier { Name = "Beauty Traders" };
        db.AddRange(cream, supplier);
        await db.SaveChangesAsync();
        Task<decimal> OnHand() => db.Stocks.AsNoTracking().Where(s => s.ProductId == cream.Id).Select(s => s.Quantity).SingleAsync();

        var order = await purchases.OrderAsync(branch, supplier.Id, "B-1", 0, [new(cream.Id, 10, 400, 18, null, null)]);
        Assert.Equal(4720m, order.Total);
        await purchases.ReceiveAsync(order.Id);
        await Assert.ThrowsAsync<BusinessException>(() => purchases.ReceiveAsync(order.Id));
        Assert.Equal(10m, await OnHand());
        Assert.Equal(400m, (await db.Products.AsNoTracking().SingleAsync(p => p.Id == cream.Id)).PurchasePrice);

        var service = new SalonService { Name = "Cream facial", Category = "Skin", DurationMinutes = 45, Price = 800, GstPercent = 18 };
        db.Add(service);
        await db.SaveChangesAsync();
        db.Add(new ServiceMaterial { ServiceId = service.Id, ProductId = cream.Id, Amount = 25 });
        await db.SaveChangesAsync();
        await new BillingService(db, app.Clock).CreateAsync(new(Guid.NewGuid(), branch, (await db.Customers.FirstAsync()).Id, null,
            [new(ItemKind.Service, service.Id, 1, null, 0)], 0, []));
        Assert.Equal(9.95m, await OnHand()); // 25 ml of a 500 ml jar

        var line = (await db.PurchaseLines.AsNoTracking().SingleAsync(l => l.PurchaseId == order.Id)).Id;
        await Assert.ThrowsAsync<BusinessException>(() => purchases.ReturnAsync(order.Id, line, 10));
        db.ChangeTracker.Clear();
        await purchases.ReturnAsync(order.Id, line, 5);
        await purchases.PayAsync(order.Id, 2360, PaymentMode.BankTransfer, "utr");
        await Assert.ThrowsAsync<BusinessException>(() => purchases.PayAsync(order.Id, 1, PaymentMode.Cash, null));
        Assert.Equal(4.95m, await OnHand());
    }
}
