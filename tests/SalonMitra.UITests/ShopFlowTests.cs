using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>The customer shop in a real browser: sizes, pictures, branch choice, cart and checkout.</summary>
[Collection("ui")]
public class ShopFlowTests(UiFixture app)
{
    [Fact]
    public async Task Customer_navigation_and_offline_fallback_keep_order_pages_out_of_storage()
    {
        await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl,
            ViewportSize = new() { Width = 390, Height = 820 }, ReducedMotion = ReducedMotion.Reduce });
        var page = await context.NewPageAsync();
        await page.GotoAsync("/shop/glow-studio");
        await page.WaitForFunctionAsync("() => !!navigator.serviceWorker.controller", null, new() { Timeout = 15000 });
        Assert.Equal(5, await page.Locator(".s-bottom a").CountAsync());
        Assert.Equal("/discover", await page.Locator(".s-bottom a").Nth(1).GetAttributeAsync("href"));
        Assert.StartsWith("/book/glow-studio", await page.Locator(".s-bottom a").Nth(2).GetAttributeAsync("href"));
        await page.GotoAsync("/shop/glow-studio/cart");
        var cached = await page.EvaluateAsync<string[]>("""
            async () => (await Promise.all((await caches.keys()).filter(k=>k.startsWith('salonmitra-static-')).map(async k =>
                (await (await caches.open(k)).keys()).map(r=>new URL(r.url).pathname)))).flat()
            """);
        Assert.Contains("/offline.html", cached);
        Assert.All(cached, path => Assert.Contains(path, new[] { "/offline.html", "/icons/icon.svg", "/icons/icon-192.png", "/icons/icon-512.png" }));
        await context.SetOfflineAsync(true);
        await page.GotoAsync("/shop/glow-studio/orders");
        Assert.Contains("No connection", await page.InnerTextAsync("body"));
        Assert.DoesNotContain("ORD-", await page.InnerTextAsync("body"));
        await context.SetOfflineAsync(false);
        await page.GotoAsync("/shop/glow-studio");
        Assert.True(await page.Locator(".s-bottom").IsVisibleAsync());
    }

    [Theory]
    [InlineData(1366, 800)]   // desktop
    [InlineData(820, 1100)]   // tablet
    [InlineData(390, 800)]    // phone
    public async Task The_shop_fits_every_screen_size_and_no_picture_is_broken_or_stretched(int width, int height)
    {
        await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height } });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        page.Console += (_, m) => { if (m.Type == "error" && !m.Text.Contains("fonts.g")) errors.Add(m.Text); };
        var folder = Path.Combine(UiFixture.Root, "artifacts", "shop", width.ToString());
        Directory.CreateDirectory(folder);
        var problems = new List<string>();
        // The demo salon has two branches, so the first visit has to ask where to pick up.
        foreach (var path in new[] { "/shop/glow-studio", "/shop/glow-studio/products", "/shop/glow-studio/styles", "/shop/glow-studio/services", "/shop/glow-studio/login" })
        {
            await page.GotoAsync(path, new() { WaitUntil = WaitUntilState.NetworkIdle });
            await page.EvaluateAsync("() => document.getElementById('branch-dialog')?.open && document.getElementById('branch-dialog').close()");
            var over = await page.EvaluateAsync<string>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth + 1 ? document.documentElement.scrollWidth + ' in ' + document.documentElement.clientWidth : ''");
            if (over != "") problems.Add($"{path}: sideways scroll {over}");
            // Every real <img> has to have loaded; the page swaps in its own illustration when a picture is missing.
            var broken = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('img')].filter(i => i.getAttribute('src') && i.complete && i.naturalWidth === 0).map(i => i.src)");
            problems.AddRange(broken.Select(b => $"{path}: broken picture {b}"));
            // Pictures sit in a fixed frame with object-fit; none may be squashed.
            var squashed = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('.frame img, .s-frame img')].filter(i => {
                const f = getComputedStyle(i).objectFit; return f !== 'cover' && f !== 'contain'; }).map(i => i.src)");
            problems.AddRange(squashed.Select(b => $"{path}: picture can stretch {b}"));
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, path.Trim('/').Replace('/', '_') + ".png"), FullPage = true });
        }
        problems.AddRange(errors);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public async Task A_customer_picks_a_branch_adds_to_the_cart_registers_and_places_an_order_without_any_online_payment_claim()
    {
        await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 900 } });
        var page = await context.NewPageAsync();
        await page.GotoAsync("/shop/glow-studio/products", new() { WaitUntil = WaitUntilState.NetworkIdle });
        // Two branches: the picker opens by itself. Choose the first listed branch by hand (no location needed).
        await page.Locator("#branch-dialog .s-branch-card button").First.ClickAsync();
        await page.WaitForURLAsync("**/products**");
        Assert.True(await page.Locator(".s-card").CountAsync() > 0, "the branch has products");
        await page.Locator(".s-card button:has-text('Add to cart')").First.ClickAsync();
        await page.GotoAsync("/shop/glow-studio/cart");
        Assert.Contains("Order summary", await page.ContentAsync());
        await page.GotoAsync("/shop/glow-studio/checkout");                // not signed in: goes to sign in
        Assert.Contains("/login", page.Url);
        await page.Locator("[data-tab=up]").ClickAsync();
        await page.Locator("form[data-pane=up] [name=name]").FillAsync("Test Shopper");
        await page.Locator("form[data-pane=up] [name=mobile]").FillAsync("9811100011");
        await page.Locator("form[data-pane=up] [name=password]").FillAsync(app.Password);
        await page.Locator("form[data-pane=up] button:not([type=button])").ClickAsync();
        await page.WaitForURLAsync("**/checkout**");
        var checkout = await page.ContentAsync();
        Assert.Contains("Pay at the branch", checkout);
        Assert.Contains("not connected", checkout);
        await page.Locator("button:has-text('Place order')").ClickAsync();
        await page.WaitForURLAsync("**/order/**");
        var text = await page.InnerTextAsync("body");
        Assert.True(text.Contains("your order is placed", StringComparison.OrdinalIgnoreCase), page.Url + "\n" + text[..Math.Min(600, text.Length)]);
        await page.GotoAsync("/shop/glow-studio/orders");
        Assert.Contains("ORD-", await page.ContentAsync());
    }
}
