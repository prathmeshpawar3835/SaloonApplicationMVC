using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SkiaSharp;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ShopTests(AppFixture app)
{
    private async Task<int> TenantAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        return (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
    }

    private ShopService Shop(AppDbContext db) => new(db, new BillingService(db, app.Clock), app.Clock);
    private ImageService Images(AppDbContext db) => new(db, new FileService(db, (IConfiguration)app.Services.GetService(typeof(IConfiguration))!), (IConfiguration)app.Services.GetService(typeof(IConfiguration))!);

    /// <summary>A product sold online at the first branch only, with 10 in stock there, plus a second branch that does not sell it.</summary>
    private async Task<(int Tenant, int Customer, int Product, int BranchA, int BranchB)> ArrangeAsync(bool online = true, decimal stock = 10)
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var a = await db.Branches.OrderBy(b => b.Id).FirstAsync();
        var b = await db.Branches.SingleOrDefaultAsync(x => x.Name == "Second shop branch") ?? db.Branches.Add(new Branch { Name = "Second shop branch", Address = "2 Lane", OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(20, 0) }).Entity;
        await db.SaveChangesAsync();
        var product = new Product { Name = "Shop serum " + Guid.NewGuid().ToString("N")[..6], Sku = Guid.NewGuid().ToString("N")[..8], SellingPrice = 500, PurchasePrice = 200, GstPercent = 18, ShowOnline = online };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        db.Stocks.Add(new BranchStock { BranchId = a.Id, ProductId = product.Id, Quantity = stock });
        db.Stocks.Add(new BranchStock { BranchId = b.Id, ProductId = product.Id, Quantity = stock });
        db.ProductBranches.Add(new ProductBranch { BranchId = a.Id, ProductId = product.Id });
        await db.SaveChangesAsync();
        var customer = (await db.Customers.FirstAsync()).Id;
        return (tenant, customer, product.Id, a.Id, b.Id);
    }

    [Fact]
    public async Task A_product_is_visible_only_at_the_branches_it_is_assigned_to_and_only_while_online_and_active()
    {
        var (tenant, _, product, a, b) = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        Assert.True(await Shop(db).VisibleProducts(a).AnyAsync(p => p.Id == product));
        Assert.False(await Shop(db).VisibleProducts(b).AnyAsync(p => p.Id == product));
        var p = await db.Products.SingleAsync(x => x.Id == product);
        p.ShowOnline = false; await db.SaveChangesAsync();
        Assert.False(await Shop(db).VisibleProducts(a).AnyAsync(x => x.Id == product));
        p.ShowOnline = true; p.IsActive = false; await db.SaveChangesAsync();
        Assert.False(await Shop(db).VisibleProducts(a).AnyAsync(x => x.Id == product));
    }

    [Fact]
    public async Task The_cart_is_priced_and_capped_on_the_server_and_items_not_sold_at_a_branch_are_dropped_on_switch()
    {
        var (tenant, _, product, a, b) = await ArrangeAsync(stock: 4);
        await using var db = app.Db(new FakeTenant(tenant));
        var cart = await Shop(db).CheckAsync(a, [new CartRequest(product, 9)]);       // asks for more than the stock
        var line = Assert.Single(cart.Lines);
        Assert.Equal(4, line.Quantity);                                                // capped to the stock
        Assert.Equal(500, line.UnitPrice);                                             // price is the server's, not the browser's
        Assert.Equal(2360m, cart.Total);                                               // 4 x 500 + 18% GST
        Assert.True(cart.CanCheckOut);
        var other = await Shop(db).CheckAsync(b, [new CartRequest(product, 1)], keepProblems: false);   // branch B does not sell it
        Assert.Empty(other.Lines);
        Assert.NotEmpty(other.Removed);
        Assert.False((await Shop(db).CheckAsync(a, [new CartRequest(987654, 1)])).Lines.Any());      // unknown product
    }

    [Fact]
    public async Task Placing_an_order_is_idempotent_validates_stock_and_leaves_stock_for_the_till()
    {
        var (tenant, customer, product, a, _) = await ArrangeAsync(stock: 3);
        var request = Guid.NewGuid();
        await using var db = app.Db(new FakeTenant(tenant));
        var first = await Shop(db).PlaceAsync(customer, a, [new CartRequest(product, 2)], "  leave at desk  ", request);
        var again = await Shop(db).PlaceAsync(customer, a, [new CartRequest(product, 2)], null, request);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(1, await db.ShopOrders.CountAsync(o => o.RequestId == request));
        Assert.StartsWith("ORD-", first.Number);
        Assert.Equal(1180m, first.Total);
        Assert.Equal("leave at desk", first.Notes);
        Assert.Equal(3, (await db.Stocks.SingleAsync(s => s.BranchId == a && s.ProductId == product)).Quantity);   // nothing taken until billed
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).PlaceAsync(customer, a, [], null, Guid.NewGuid()));                // empty
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).PlaceAsync(customer, a, [new CartRequest(product, 1)], null, Guid.Empty));
        Assert.True(await db.Notifications.AnyAsync(n => n.Url == "/ShopOrders" && n.Title.Contains(first.Number)));
    }

    [Fact]
    public async Task A_product_that_is_out_of_stock_cannot_be_ordered()
    {
        var (tenant, customer, product, a, _) = await ArrangeAsync(stock: 0);
        await using var db = app.Db(new FakeTenant(tenant));
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).PlaceAsync(customer, a, [new CartRequest(product, 1)], null, Guid.NewGuid()));
    }

    [Fact]
    public async Task A_customer_cancels_only_their_own_open_order_and_staff_completing_it_bills_it_and_takes_the_stock()
    {
        var (tenant, customer, product, a, _) = await ArrangeAsync(stock: 5);
        await using var db = app.Db(new FakeTenant(tenant));
        var order = await Shop(db).PlaceAsync(customer, a, [new CartRequest(product, 2)], null, Guid.NewGuid());
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).CancelByCustomerAsync(order.Id, customer + 999));   // somebody else's
        await Shop(db).SetStatusAsync(order.Id, ShopOrderStatus.Confirmed, null, null);
        await Shop(db).SetStatusAsync(order.Id, ShopOrderStatus.Completed, PaymentMode.Cash, null);
        var done = await db.ShopOrders.SingleAsync(o => o.Id == order.Id);
        Assert.Equal(ShopOrderStatus.Completed, done.Status);
        Assert.NotNull(done.InvoiceId);
        Assert.Equal(3, (await db.Stocks.SingleAsync(s => s.BranchId == a && s.ProductId == product)).Quantity);
        Assert.Equal(1180m, (await db.Invoices.SingleAsync(i => i.Id == done.InvoiceId)).Total);
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).CancelByCustomerAsync(order.Id, customer));          // completed: too late
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).SetStatusAsync(order.Id, ShopOrderStatus.Placed, null, null));
    }

    [Fact]
    public async Task Reservations_protect_the_last_unit_from_other_orders_and_the_till_until_released()
    {
        var (tenant, customer, product, branch, _) = await ArrangeAsync(stock: 1);
        async Task<ShopOrder?> TryOrderAsync()
        {
            await using var context = app.Db(new FakeTenant(tenant));
            try { return await Shop(context).PlaceAsync(customer, branch, [new CartRequest(product, 1)], null, Guid.NewGuid()); }
            catch (BusinessException) { return null; }
        }

        var results = await Task.WhenAll(TryOrderAsync(), TryOrderAsync());
        var held = Assert.Single(results.OfType<ShopOrder>());
        await using var db = app.Db(new FakeTenant(tenant));
        Assert.Equal(0, (await Shop(db).StockAsync(branch, [product]))[product]);
        Assert.False(await Shop(db).InStockProducts(branch).AnyAsync(p => p.Id == product));
        var till = new BillingService(db, app.Clock);
        await Assert.ThrowsAsync<BusinessException>(() => till.CreateAsync(new BillRequest(Guid.NewGuid(), branch, null, null,
            [new BillItem(ItemKind.Product, product, 1, null, 0)], 0, [new BillPayment(PaymentMode.Cash, 590, null)])));
        db.ChangeTracker.Clear();
        await Shop(db).CancelByCustomerAsync(held.Id, customer);
        Assert.Equal(1, (await Shop(db).StockAsync(branch, [product]))[product]);
        var newOrder = await TryOrderAsync();
        Assert.NotNull(newOrder);

        await db.ShopOrders.Where(o => o.Id == newOrder.Id).ExecuteUpdateAsync(update =>
            update.SetProperty(o => o.ReservedUntilUtc, app.Clock.UtcNow.AddSeconds(-1)));
        Assert.Equal(1, (await Shop(db).StockAsync(branch, [product]))[product]);
        await using var jobDb = app.Db(new FakeTenant(null));
        await Shop(jobDb).ExpireReservationsAsync();
        Assert.Equal(ShopOrderStatus.Cancelled, await db.ShopOrders.Where(o => o.Id == newOrder.Id).Select(o => o.Status).SingleAsync());
    }

    [Fact]
    public async Task Saved_products_are_private_and_recent_products_can_be_cleared()
    {
        var (_, _, product, branch, _) = await ArrangeAsync();
        const string root = "/shop/glow-studio";
        using var customer = app.Browser();
        using var outsider = app.Browser();
        async Task<HttpResponseMessage> PostAsync(HttpClient client, string source, string action, params (string, string)[] fields)
        {
            var token = await AppFixture.TokenAsync(client, source);
            return await client.PostAsync(root + action, AppFixture.Form([("__RequestVerificationToken", token), .. fields]));
        }
        using var register = await PostAsync(customer, root + "/login", "/register",
            ("name", "Wishlist customer"), ("mobile", "9000044141"), ("password", app.Password));
        Assert.Equal(HttpStatusCode.Redirect, register.StatusCode);
        using var chooseBranch = await PostAsync(customer, root, "/branch", ("branchId", branch.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, chooseBranch.StatusCode);

        var productPage = root + "/product/" + product;
        using var save = await PostAsync(customer, productPage, "/saved", ("productId", product.ToString()), ("save", "true"));
        Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
        Assert.Contains(productPage, await customer.GetStringAsync(root + "/saved"));
        Assert.Equal(HttpStatusCode.Redirect, (await outsider.GetAsync(root + "/saved")).StatusCode);
        Assert.Contains("Recently viewed", await customer.GetStringAsync(root));
        using var clear = await PostAsync(customer, root, "/recent/clear");
        Assert.Equal(HttpStatusCode.Redirect, clear.StatusCode);
        Assert.DoesNotContain("Recently viewed", await customer.GetStringAsync(root));
    }

    [Fact]
    public async Task Branches_are_listed_nearest_first_and_the_distance_is_correct()
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var branches = await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Id).Take(2).ToListAsync();
        if (branches.Count < 2) { db.Branches.Add(new Branch { Name = "Far branch", Address = "x", OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(20, 0) }); await db.SaveChangesAsync(); branches = await db.Branches.Where(b => b.IsActive).OrderBy(b => b.Id).Take(2).ToListAsync(); }
        branches[0].Latitude = 19.0760; branches[0].Longitude = 72.8777;     // Mumbai
        branches[1].Latitude = 18.5204; branches[1].Longitude = 73.8567;     // Pune
        await db.SaveChangesAsync();
        var fromThane = await Shop(db).BranchesAsync(19.2183, 72.9781);
        var located = fromThane.Where(c => c.DistanceKm is not null).ToList();
        Assert.Equal(branches[0].Id, located[0].Id);
        Assert.InRange(located[0].DistanceKm!.Value, 15, 25);
        Assert.True(located[0].DistanceKm < located[1].DistanceKm);
        Assert.InRange(ShopService.Haversine(19.0760, 72.8777, 18.5204, 73.8567), 115, 125);     // Mumbai to Pune by air
        Assert.Equal(0, ShopService.Haversine(10, 10, 10, 10), 6);
    }

    private static byte[] Picture(int w, int h)
    {
        using var bmp = new SKBitmap(w, h);
        using (var c = new SKCanvas(bmp)) { c.Clear(SKColors.White); using var p = new SKPaint { Color = SKColors.Purple }; c.DrawCircle(w * .3f, h * .5f, Math.Min(w, h) * .2f, p); }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    [Fact]
    public async Task Pictures_are_cut_to_the_kind_ratio_never_enlarged_and_the_original_is_kept()
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var png = Picture(1600, 1000);
        var style = await Images(db).AddAsync("style", 1, "look.png", new MemoryStream(png), .5m, .5m, 1, "A look");
        var (bytes, type) = (await Images(db).RenderAsync(style, 480, false))!.Value;
        using (var bmp = SKBitmap.Decode(bytes)) { Assert.Equal(480, bmp.Width); Assert.Equal(600, bmp.Height); }      // 4:5
        Assert.Equal("image/jpeg", type);
        var web = (await Images(db).RenderAsync(style, 480, true))!.Value;
        Assert.Equal("image/webp", web.ContentType);

        var product = await Images(db).AddAsync("product", 1, "p.png", new MemoryStream(png), .5m, .5m, 1, null);
        using (var bmp = SKBitmap.Decode((await Images(db).RenderAsync(product, 960, false))!.Value.Bytes)) Assert.Equal(960m / 1600m, (decimal)bmp.Width / 1600m * (1600m / 960m) * (960m / 1600m), 3); // sanity: decodes
        var banner = await Images(db).AddAsync("banner", 0, "b.png", new MemoryStream(png), .5m, .5m, 1, null);
        using (var bmp = SKBitmap.Decode((await Images(db).RenderAsync(banner, 1600, false))!.Value.Bytes)) Assert.True(bmp.Width <= 1600 && Math.Abs(bmp.Width / (double)bmp.Height - 21d / 9) < .05);
        var small = await Images(db).AddAsync("service", 1, "s.png", new MemoryStream(Picture(320, 240)), .5m, .5m, 1, null);
        using (var bmp = SKBitmap.Decode((await Images(db).RenderAsync(small, 1280, false))!.Value.Bytes)) Assert.True(bmp.Width <= 320);   // never enlarged past the real pixels

        var file = await db.Files.IgnoreQueryFilters().SingleAsync(f => f.Id == style.FileId);
        Assert.False(file.IsPublic);
        await Assert.ThrowsAsync<BusinessException>(() => Images(db).AddAsync("style", 1, "bad.png", new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]), .5m, .5m, 1, null));
        await Images(db).DeleteAsync(style.Id);
        Assert.False(await db.ItemImages.AnyAsync(i => i.Id == style.Id));
    }

    [Fact]
    public async Task The_media_endpoint_hides_pictures_of_unpublished_items_and_private_profile_pictures()
    {
        var (tenant, _, product, a, _) = await ArrangeAsync(online: false);
        ItemImage image;
        await using (var db = app.Db(new FakeTenant(tenant)))
        {
            image = await Images(db).AddAsync("product", product, "p.png", new MemoryStream(Picture(800, 800)), .5m, .5m, 1, null);
            (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = true;
            await db.SaveChangesAsync();
        }
        var anonymous = app.Browser();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{image.Id}?w=480")).StatusCode);      // product not online
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Products.SingleAsync(p => p.Id == product)).ShowOnline = true; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/media/{image.Id}?w=480")).StatusCode);
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = false; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{image.Id}?w=480")).StatusCode);      // shop closed
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = true; await db.SaveChangesAsync(); }

        ItemImage profile;
        await using (var db = app.Db(new FakeTenant(tenant))) profile = await Images(db).AddAsync("profile", 1, "me.png", new MemoryStream(Picture(400, 400)), .5m, .5m, 1, null);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{profile.Id}?w=160")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{image.Id}/source")).StatusCode);      // source is staff-only
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/media/{profile.Id}?w=160")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/media/{image.Id}/source")).StatusCode);
    }

    [Fact]
    public async Task The_public_shop_is_closed_until_the_owner_opens_it_and_pages_never_show_other_branches_stock_or_costs()
    {
        var (tenant, _, product, _, _) = await ArrangeAsync();
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = false; await db.SaveChangesAsync(); }
        var anonymous = app.Browser();
        var closed = await anonymous.GetStringAsync("/shop/glow-studio");
        Assert.Contains("not open", closed);
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = true; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/shop/no-such-salon")).StatusCode);
        foreach (var path in new[] { "", "/products", "/services", "/styles", "/cart", "/login" })
            Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync("/shop/glow-studio" + path)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync("/shop/glow-studio/checkout")).StatusCode);   // sign in first
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync("/shop/glow-studio/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync("/shop/glow-studio/account")).StatusCode);
        var page = await anonymous.GetStringAsync("/shop/glow-studio/products");
        Assert.DoesNotContain("PurchasePrice", page);
    }

    [Fact]
    public async Task Staff_pages_for_the_store_and_orders_need_a_signed_in_owner_or_biller()
    {
        var anonymous = app.Browser();
        foreach (var path in new[] { "/Owner/Storefront", "/ShopOrders" })
        {
            var r = await anonymous.GetAsync(path);
            Assert.True(r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, path);
        }
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        foreach (var path in new[] { "/Owner/Storefront", "/Owner/Storefront?tab=products", "/Owner/Storefront?tab=styles", "/Owner/Storefront?tab=branches", "/Owner/Storefront?tab=banners", "/Owner/Storefront?tab=services", "/ShopOrders", "/ShopOrders?status=all" })
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(path)).StatusCode);
    }
}
