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
    public async Task Related_products_show_stock_after_holds_at_the_selected_branch()
    {
        var (tenant, slug) = await app.CreateGrowthSalonAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        const string category = "Recommendation stock test";
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenant);
        salon.ShopEnabled = true;
        var a = await db.Branches.Select(x => x.Id).SingleAsync();
        var otherBranch = db.Branches.Add(new Branch { Name = "Other product branch" }).Entity;
        var customer = db.Customers.Add(new Customer { FullName = "Inventory test customer", Mobile = "9000019125" }).Entity;
        var product = db.Products.Add(new Product { Name = "Main product", Sku = "MAIN-STOCK", ShowOnline = true,
            Category = category, SellingPrice = 300 }).Entity;
        var related = db.Products.Add(new Product { Name = "Related branch serum", Sku = "RELATED-STOCK", ShowOnline = true,
            Category = category, SellingPrice = 200 }).Entity;
        var excluded = db.Products.Add(new Product { Name = "Offsite recommendation", Sku = "OFFSITE-STOCK", ShowOnline = true,
            Category = category, SellingPrice = 200 }).Entity;
        await db.SaveChangesAsync();
        var b = otherBranch.Id;
        db.ProductBranches.AddRange(new ProductBranch { BranchId = a, ProductId = product.Id }, new ProductBranch { BranchId = b, ProductId = product.Id },
            new ProductBranch { BranchId = a, ProductId = related.Id }, new ProductBranch { BranchId = b, ProductId = related.Id },
            new ProductBranch { BranchId = b, ProductId = excluded.Id });
        db.Stocks.AddRange(new BranchStock { BranchId = a, ProductId = related.Id, Quantity = 1 },
            new BranchStock { BranchId = b, ProductId = related.Id, Quantity = 7 });
        await db.SaveChangesAsync();
        await Shop(db).PlaceAsync(customer.Id, a, [new(related.Id, 1)], null, Guid.NewGuid());

        using var client = app.Browser();
        async Task<string> PageAt(int branch)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/shop/{slug}/product/{product.Id}");
            request.Headers.Add("Cookie", $"sm_branch_{tenant}={branch}");
            using var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        var first = await PageAt(a);
        Assert.Contains(related.Name, first);
        Assert.Contains("Out of stock", first);
        Assert.DoesNotContain(excluded.Name, first);
        var second = await PageAt(b);
        Assert.Contains(related.Name, second);
        Assert.Contains(excluded.Name, second);
        Assert.Contains("In stock", second);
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
    public async Task Changed_price_requires_review_and_leaves_no_reservation()
    {
        var (tenant, customer, product, a, _) = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var shop = Shop(db);
        var quote = await shop.CheckAsync(a, [new(product, 1)]);
        var request = Guid.NewGuid();
        await db.Products.Where(p => p.Id == product).ExecuteUpdateAsync(u => u.SetProperty(p => p.SellingPrice, 600m));
        await Assert.ThrowsAsync<BusinessException>(() =>
            shop.PlaceAsync(customer, a, [new(product, 1)], null, request, quote.QuoteDigest()));
        Assert.False(await db.ShopOrders.AnyAsync(o => o.RequestId == request));
    }

    [Fact]
    public async Task Two_checkouts_compete_for_one_unit_and_other_stock_writers_respect_the_winner()
    {
        var (tenant, customer, product, a, b) = await ArrangeAsync(stock: 1);
        async Task<ShopOrder?> Buy()
        {
            await using var attempt = app.Db(new FakeTenant(tenant));
            try { return await Shop(attempt).PlaceAsync(customer, a, [new(product, 1)], null, Guid.NewGuid()); }
            catch (BusinessException ex) when (ex.Message.Contains("out of stock")) { return null; }
        }
        var orders = await Task.WhenAll(Buy(), Buy());
        var order = Assert.Single(orders.OfType<ShopOrder>());
        await using var db = app.Db(new FakeTenant(tenant));
        Assert.Equal(0m, (await Shop(db).StockAsync(a, [product]))[product]);
        Assert.Equal(1m, (await Shop(db).StockAsync(b, [product]))[product]);
        Assert.False(await Shop(db).InStockProductIds(a).ContainsAsync(product));
        await Assert.ThrowsAsync<BusinessException>(() => Shop(db).PlaceAsync(customer, b, [new(product, 1)], null, order.RequestId));
        var billing = new BillingService(db, app.Clock);
        var sale = new BillRequest(Guid.NewGuid(), a, customer, null, [new(ItemKind.Product, product, 1, null, 0)], 0, []);
        await Assert.ThrowsAsync<BusinessException>(() => billing.CreateAsync(sale));
        await Assert.ThrowsAsync<BusinessException>(() => billing.AdjustStockAsync(a, product, -1, "count"));
        await Assert.ThrowsAsync<BusinessException>(() => new PurchaseService(db, app.Clock)
            .WriteOffAsync(a, product, 1, StockMovementType.Damaged, "broken"));
        await Shop(db).CancelByCustomerAsync(order.Id, customer);
        Assert.True(await Shop(db).InStockProductIds(a).ContainsAsync(product));
        Assert.False(await db.StockMovements.AnyAsync(m => m.ProductId == product));
        Assert.False(await db.Invoices.AnyAsync(i => i.RequestId == sale.RequestId));
    }

    [Fact]
    public async Task Expiry_releases_units_without_a_worker_and_an_old_order_cannot_take_a_new_hold()
    {
        var (tenant, customer, product, a, _) = await ArrangeAsync(stock: 2);
        await using var db = app.Db(new FakeTenant(tenant));
        var shop = Shop(db);
        var old = await shop.PlaceAsync(customer, a, [new(product, 1)], null, Guid.NewGuid());
        await Assert.ThrowsAsync<BusinessException>(() => shop.PlaceAsync(customer, a, [new(product, 2)], null, Guid.NewGuid()));
        await db.ShopOrders.Where(o => o.Id == old.Id).ExecuteUpdateAsync(x => x.SetProperty(o => o.ReservedUntilUtc, app.Clock.UtcNow.AddMinutes(-1)));
        var next = await shop.PlaceAsync(customer, a, [new(product, 2)], null, Guid.NewGuid());
        await Assert.ThrowsAsync<BusinessException>(() => shop.SetStatusAsync(old.Id, ShopOrderStatus.Ready, null, null));
        await Assert.ThrowsAsync<BusinessException>(() => shop.SetStatusAsync(old.Id, ShopOrderStatus.Completed, PaymentMode.Cash, null));
        await shop.CancelByCustomerAsync(old.Id, customer);
        async Task<bool> Pickup()
        {
            await using var attempt = app.Db(new FakeTenant(tenant));
            try { await Shop(attempt).SetStatusAsync(next.Id, ShopOrderStatus.Completed, PaymentMode.Cash, null); return true; }
            catch (BusinessException ex) when (ex.Message.Contains("cannot be set")) { return false; }
        }
        Assert.Single(await Task.WhenAll(Pickup(), Pickup()), done => done);
        var completed = await db.ShopOrders.AsNoTracking().SingleAsync(o => o.Id == next.Id);
        Assert.Null(completed.ReservedUntilUtc);
        Assert.NotNull(completed.InvoiceId);
        Assert.Single(await db.StockMovements.Where(m => m.ProductId == product).ToListAsync());
        Assert.Equal(0m, await db.Stocks.Where(s => s.BranchId == a && s.ProductId == product).Select(s => s.Quantity).SingleAsync());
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
    public async Task The_media_endpoint_only_allows_public_caching_for_published_pictures()
    {
        var (tenant, _, product, _, _) = await ArrangeAsync(online: false);
        ItemImage image;
        await using (var db = app.Db(new FakeTenant(tenant)))
        {
            image = await Images(db).AddAsync("product", product, "p.png", new MemoryStream(Picture(800, 800)), .5m, .5m, 1, null);
            (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = true;
            await db.SaveChangesAsync();
        }
        using var anonymous = app.Browser();
        using var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var imageUrl = $"/media/{image.Id}?w=480";
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(imageUrl)).StatusCode);
        using var preview = await owner.GetAsync(imageUrl);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.True(preview.Headers.CacheControl is { Private: true, NoStore: true });
        Assert.Null(preview.Headers.ETag);
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Products.SingleAsync(p => p.Id == product)).ShowOnline = true; await db.SaveChangesAsync(); }
        using var published = await anonymous.GetAsync(imageUrl);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        Assert.True(published.Headers.CacheControl is { Public: true });
        using var conditional = new HttpRequestMessage(HttpMethod.Get, imageUrl);
        conditional.Headers.IfNoneMatch.Add(Assert.IsType<System.Net.Http.Headers.EntityTagHeaderValue>(published.Headers.ETag));
        using var revalidated = await anonymous.SendAsync(conditional);
        Assert.Equal(HttpStatusCode.NotModified, revalidated.StatusCode);
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = false; await db.SaveChangesAsync(); }
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{image.Id}?w=480")).StatusCode);      // shop closed
        await using (var db = app.Db(new FakeTenant(tenant))) { (await db.Tenants.SingleAsync(t => t.Id == tenant)).ShopEnabled = true; await db.SaveChangesAsync(); }

        const string mobile = "9000000042";
        const string shopLogin = "/shop/glow-studio/login";
        using var customer = app.Browser();
        var token = await AppFixture.TokenAsync(customer, shopLogin);
        using var registration = await customer.PostAsync("/shop/glow-studio/register", AppFixture.Form(
            ("__RequestVerificationToken", token), ("name", "Media test customer"), ("mobile", mobile), ("password", app.Password)));
        Assert.Equal(HttpStatusCode.Redirect, registration.StatusCode);

        ItemImage profile;
        await using (var db = app.Db(new FakeTenant(tenant)))
        {
            var customerId = await db.Customers.Where(c => c.Mobile == mobile).Select(c => c.Id).SingleAsync();
            profile = await Images(db).AddAsync("profile", customerId, "me.png", new MemoryStream(Picture(400, 400)), .5m, .5m, 1, null);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{profile.Id}?w=160")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/media/{image.Id}/source")).StatusCode);      // source is staff-only
        using var ownProfile = await customer.GetAsync($"/media/{profile.Id}?w=160");
        Assert.Equal(HttpStatusCode.OK, ownProfile.StatusCode);
        Assert.True(ownProfile.Headers.CacheControl is { Private: true, NoStore: true });
        Assert.Null(ownProfile.Headers.ETag);
        await using (var db = app.Db(new FakeTenant(tenant)))
        {
            var account = await db.Customers.SingleAsync(c => c.Id == profile.ItemId);
            account.PortalSecurityStamp = Guid.NewGuid();
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.NotFound, (await customer.GetAsync($"/media/{profile.Id}?w=160")).StatusCode);
        using var profilePreview = await owner.GetAsync($"/media/{profile.Id}?w=160");
        Assert.Equal(HttpStatusCode.OK, profilePreview.StatusCode);
        Assert.True(profilePreview.Headers.CacheControl is { Private: true, NoStore: true });
        Assert.Null(profilePreview.Headers.ETag);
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
