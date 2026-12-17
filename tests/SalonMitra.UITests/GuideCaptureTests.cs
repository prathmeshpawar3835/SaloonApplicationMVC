using System.Text.Json;
using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>
/// Not a check, a generator: opens every screen as each kind of user, saves a screenshot and the visible
/// headings, buttons and fields to artifacts/guide, for building the user guide PDF.
/// It only runs when the environment variable GUIDE is set, so the normal test run is unaffected.
/// </summary>
[Collection("ui")]
public class GuideCaptureTests(UiFixture app)
{
    private sealed record Shot(string Key, string Role, string Url, string Title, string[] Headings, string[] Buttons, string[] Fields, string[] Tabs, string Note);

    private const string Describe = @"() => {
        const clean = t => (t || '').replace(/\s+/g, ' ').trim();
        const uniq = a => [...new Set(a.map(clean).filter(x => x && x.length < 90))];
        const visible = e => e.offsetParent !== null || e.getClientRects().length > 0;
        const main = document.querySelector('main') || document.body;
        return {
            title: clean((document.querySelector('.topbar h1, main h1, h1') || {}).innerText),
            headings: uniq([...main.querySelectorAll('h2, h3, summary')].filter(visible).map(e => e.innerText)).slice(0, 14),
            buttons: uniq([...main.querySelectorAll('button, a.btn, input[type=submit]')].filter(visible).map(e => e.innerText || e.value)).slice(0, 26),
            fields: uniq([...main.querySelectorAll('label, th')].filter(visible).map(e => e.innerText)
                .concat([...main.querySelectorAll('input[placeholder], textarea[placeholder]')].filter(visible).map(e => 'Search: ' + e.placeholder))).slice(0, 34),
            tabs: uniq([...main.querySelectorAll('[role=tab], .nav-tabs a, .nav-pills a')].filter(visible).map(e => e.innerText)).slice(0, 10)
        };
    }";

    private static readonly string[] Owner =
    [
        "/Owner/Dashboard", "/Owner/Setup", "/Queue", "/Queue/Poster", "/Assistant", "/Appointments", "/Appointments?view=month", "/Billing", "/Billing/History", "/Customers", "/Customers/History/1", "/Customers/Duplicates",
        "/Owner/Services", "/Owner/Catalogue", "/Owner/Catalogue/Labels", "/Owner/Products", "/Owner/Stock", "/Owner/Stock/Count", "/Owner/Suppliers", "/Owner/Purchases",
        "/Owner/Staff", "/Owner/Permissions", "/Owner/Team", "/Owner/Team/Profile/1", "/Owner/Attendance", "/Owner/Attendance/Month", "/Owner/Attendance/Shifts", "/Owner/Leave", "/Owner/Payroll",
        "/Owner/Offers", "/Owner/Marketing", "/Owner/Accounts", "/Owner/Reports", "/Owner/Branches", "/Owner/Theme", "/Owner/Settings", "/Owner/Settings/Audit",
        "/Owner/Subscription", "/Notifications", "/Support", "/Support/Help",
        "/Waitlist", "/NoShowFees", "/GiftCards", "/Consents", "/Rebook", "/Customers/Ledger/1", "/Owner/Khata", "/Owner/Reviews", "/Owner/Insights", "/Owner/Accounting",
        "/Owner/Storefront?tab=settings", "/Owner/Storefront?tab=products", "/Owner/Storefront?tab=services", "/Owner/Storefront?tab=styles", "/Owner/Storefront?tab=branches", "/Owner/Storefront?tab=banners", "/ShopOrders",
        "/Owner/Catalogue/Pricing/1", "/Owner/Stock/Materials/1", "/Account/Preferences", "/Account/Sessions", "/Account/Password", "/Security/TwoFactor"
    ];
    private static readonly string[] Staff = ["/Employee/Dashboard", "/Employee/Dashboard/Attendance", "/Employee/Dashboard/Pay", "/Employee/Dashboard/Profile", "/Support/Help"];
    private static readonly string[] Admin =
    [
        "/SuperAdmin/Dashboard", "/SuperAdmin/Salons", "/SuperAdmin/Salons/Create", "/SuperAdmin/Plans", "/SuperAdmin/Plans/Edit", "/SuperAdmin/Revenue", "/SuperAdmin/Revenue/Reconcile",
        "/SuperAdmin/PlatformReports", "/SuperAdmin/Config", "/SuperAdmin/Platform", "/SuperAdmin/System", "/Support", "/SuperAdmin/SupportAccess?id=1", "/Support/Help"
    ];
    private static readonly string[] Public = ["/Account/Start", "/Account/Login?portal=Owner", "/Account/Login?portal=Employee", "/Account/Login?portal=SuperAdmin", "/Security/Forgot", "/Signup", "/discover", "/queue/glow-studio/join", "/queue/glow-studio/board"];

    private IPlaywright? _pw; private IBrowser? _browser;
    // The long capture asks a lot of the browser, so start a fresh one whenever the shared one has gone.
    private async Task<IBrowserContext> Ctx(bool phone)
    {
        if (_browser is null || !_browser.IsConnected)
        {
            _pw ??= await Playwright.CreateAsync();
            _browser = await _pw.Chromium.LaunchAsync(new() { Channel = "msedge", Headless = true });
        }
        return await _browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = phone ? new() { Width = 375, Height = 812 } : new() { Width = 1366, Height = 800 }, HasTouch = phone, IsMobile = phone, ReducedMotion = ReducedMotion.Reduce });
    }

    private static string KeyOf(string role, string url) => role + "_" + url.Trim('/').Replace('/', '_').Replace('?', '_').Replace('=', '_').Replace('&', '_');

    [Fact]
    public async Task Capture_every_screen_for_the_user_guide()
    {
        if (Environment.GetEnvironmentVariable("GUIDE") is null) return;
        var folder = Path.Combine(UiFixture.Root, "artifacts", "guide");
        Directory.CreateDirectory(Path.Combine(folder, "img"));
        var shots = new List<Shot>();
        var problems = new List<string>();
        // Some buttons ask "Are you sure?" in the app's own dialog; say yes when it does.
        static async Task Ask(IPage page)
        {
            await page.WaitForTimeoutAsync(300);
            var yes = page.Locator("dialog[open] button.btn-primary, dialog[open] button.btn-danger").First;
            if (await yes.CountAsync() > 0 && await yes.IsVisibleAsync()) await yes.ClickAsync();
        }

        async Task Take(IPage page, string role, string url, string note = "", string? key = null)
        {
            key ??= KeyOf(role, url);
            IResponse? response;
            try { response = await page.GotoAsync(url.StartsWith("http") ? url : app.BaseUrl + url, new() { WaitUntil = WaitUntilState.Load }); }
            catch (Exception e) when (e is TimeoutException or PlaywrightException) { return; }
            if (response?.Status is not 200) return;
            await page.WaitForTimeoutAsync(350);
            await Snap(page, role, url, note, key);
        }
        async Task Snap(IPage page, string role, string url, string note, string key)
        {
            var height = await page.EvaluateAsync<int>("document.documentElement.scrollHeight");
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, "img", key + ".jpg"), Type = ScreenshotType.Jpeg, Quality = 72, FullPage = true, Clip = new() { X = 0, Y = 0, Width = 1366, Height = Math.Min(height, 1500) } });
            var d = await page.EvaluateAsync<JsonElement>(Describe);
            string[] List(string n) => d.GetProperty(n).EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
            shots.Add(new Shot(key, role, url, d.GetProperty("title").GetString() ?? "", List("headings"), List("buttons"), List("fields"), List("tabs"), note));
        }

        // Signed out.
        await using (var context = await Ctx(false))
        {
            var page = await context.NewPageAsync();
            foreach (var url in Public) await Take(page, "Public", url);
            foreach (var url in new[] { "/book/glow-studio", "/book/glow-studio/login", "/book/glow-studio/terms", "/book/glow-studio/privacy", "/book/glow-studio/help" })
                await Take(page, "Customer", url);

            // A customer booking: choose, see free times, register, confirm, see My bookings.
            await page.GotoAsync(app.BaseUrl + "/book/glow-studio");
            await page.CheckAsync("input[name=serviceIds] >> nth=0");
            var date = DateTime.Today.AddDays(2).ToString("yyyy-MM-dd");
            await page.FillAsync("input[name=date]", date);
            await page.ClickAsync("text=Show free times");
            await page.WaitForLoadStateAsync();
            await Snap(page, "Customer", "/book/glow-studio (free times shown)", "After choosing a service and a date and pressing Show free times.", "Customer_book_times");
            await page.ClickAsync("text=Sign in to book");
            var register = "form[action*='/register' i]";
            await page.FillAsync($"{register} input[name=name]", "Guide Customer");
            await page.FillAsync($"{register} input[name=mobile]", "9" + Random.Shared.Next(100000000, 999999999));
            await page.FillAsync($"{register} input[name=password]", app.Password);
            await Snap(page, "Customer", "/book/glow-studio/login (register)", "Register form filled in.", "Customer_register");
            await page.ClickAsync($"{register} button");
            await page.WaitForLoadStateAsync();
            await Snap(page, "Customer", "/book/glow-studio (pick a time)", "After signing in the free times can be chosen.", "Customer_pick_time");
            await page.Locator(".slots label").First.ClickAsync();
            await Snap(page, "Customer", "/book/glow-studio (confirm)", "A time chosen, ready to confirm.", "Customer_confirm");
            await page.ClickAsync("text=Confirm booking");
            await page.WaitForLoadStateAsync();
            await Snap(page, "Customer", "/book/glow-studio/mine", "My bookings after the booking is made.", "Customer_mine");
        }

        // The customer shop, from browsing to a placed order.
        await using (var context = await Ctx(false))
        {
            var page = await context.NewPageAsync();
            async Task Shop(string key, string path)
            {
                await page.GotoAsync(app.BaseUrl + path);
                await page.EvaluateAsync("() => { const d = document.getElementById('branch-dialog'); if (d && d.open) d.close(); }");
                await page.WaitForTimeoutAsync(500);
                await Snap(page, "Shop", path, "", key);
            }
            try
            {
                await page.GotoAsync(app.BaseUrl + "/shop/glow-studio");
                await page.WaitForTimeoutAsync(900);
                await Snap(page, "Shop", "/shop/glow-studio", "The branch picker.", "Shop_branch_picker");
                await page.Locator("#branch-dialog .s-branch-card button").First.ClickAsync();
                await page.WaitForLoadStateAsync();
                await Shop("Shop_home", "/shop/glow-studio");
                await Shop("Shop_styles", "/shop/glow-studio/styles");
                await Shop("Shop_services", "/shop/glow-studio/services");
                await Shop("Shop_products", "/shop/glow-studio/products");
                await page.Locator(".s-card a:has-text('Details')").First.ClickAsync();
                await page.WaitForLoadStateAsync();
                await Snap(page, "Shop", "/shop/glow-studio/product", "", "Shop_product");
                await page.Locator(".s-buy button:has-text('Add to cart')").ClickAsync();
                await page.WaitForLoadStateAsync();
                await Shop("Shop_cart", "/shop/glow-studio/cart");
                await Shop("Shop_login", "/shop/glow-studio/login");
                await page.Locator("[data-tab=up]").ClickAsync();
                await page.Locator("form[data-pane=up] [name=name]").FillAsync("Riya Sharma");
                await page.Locator("form[data-pane=up] [name=mobile]").FillAsync("9811100022");
                await page.Locator("form[data-pane=up] [name=password]").FillAsync(app.Password);
                await Snap(page, "Shop", "/shop/glow-studio/login", "", "Shop_register");
                await page.Locator("form[data-pane=up] button:not([type=button])").ClickAsync();
                await page.WaitForLoadStateAsync();
                await Shop("Shop_checkout", "/shop/glow-studio/checkout");
                await page.Locator("button:has-text('Place order')").ClickAsync();
                await page.WaitForURLAsync("**/order/**");
                await Snap(page, "Shop", "/shop/glow-studio/order", "", "Shop_order");
                await Shop("Shop_orders", "/shop/glow-studio/orders");
                await Shop("Shop_account", "/shop/glow-studio/account");
            }
            catch (Exception e) when (e is PlaywrightException or TimeoutException) { problems.Add("shop: " + e.Message); }
        }

        // Owner.
        await using (var context = await Ctx(false))
        {
            var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
            // Sample records made through the screens themselves, so detail pages are not empty.
            async Task Try(string what, Func<Task> act) { try { await act(); } catch (Exception e) when (e is PlaywrightException or TimeoutException) { problems.Add(what + ": " + e.Message.Split('\n')[0]); } }
            async Task Go(string url) { await page.GotoAsync(app.BaseUrl + url); await page.WaitForTimeoutAsync(300); }
            page.Dialog += async (_, d) => await d.AcceptAsync();
            await Try("hand over", async () =>
            {
                await Go("/ShopOrders");
                await Snap(page, "Owner", "/ShopOrders", "A new order waiting.", "Owner_ShopOrders_new");
                await page.Locator("select[name=mode]").First.SelectOptionAsync("Cash");
                await page.Locator("button:has-text('Bill and hand over')").First.ClickAsync();
                await Ask(page);
                await page.WaitForTimeoutAsync(900);
                await Go("/Billing/Invoice/1");
                await Snap(page, "Owner", "/Billing/Invoice/{id}", "", "Owner_Invoice");
            });
            await Try("gift card", async () =>
            {
                await Go("/GiftCards");
                await page.FillAsync("input[name=value]", "1000");
                await page.FillAsync("input[name=recipientName]", "Meera Iyer");
                await page.Locator("button:has-text('Sell and show the card')").ClickAsync();
                await Ask(page);
                await page.WaitForTimeoutAsync(900);
                await Snap(page, "Owner", "/GiftCards/Card/{id}", "", "Owner_GiftCard");
            });
            await Try("consent", async () =>
            {
                await Go("/Consents");
                await page.EvaluateAsync("() => document.querySelectorAll('details').forEach(d => d.open = true)");
                await page.Locator("input[name=title]").Last.FillAsync("Hair colour consent");
                await page.Locator("textarea[name=body]").Last.FillAsync("I understand that hair colour can irritate the skin and agree to the treatment.");
                await page.Locator("textarea[name=questions]").Last.FillAsync("Do you have any allergies?\nHave you had a reaction to hair colour before?");
                await page.Locator("button:has-text('Save form')").Last.ClickAsync();
                await page.WaitForTimeoutAsync(900);
                await page.Locator("select[name=customerId]").First.SelectOptionAsync(new SelectOptionValue { Index = 1 });
                await page.Locator("select[name=templateId]").First.SelectOptionAsync(new SelectOptionValue { Index = 1 });
                await page.Locator("button:has-text('Create the link')").ClickAsync();
                await page.WaitForTimeoutAsync(900);
                await Snap(page, "Owner", "/Consents/Details/{id}", "", "Owner_Consent_details");
                var link = await page.Locator("a:has-text('Open to sign on this device')").GetAttributeAsync("href");
                if (link is not null) { await page.GotoAsync(link.StartsWith("http") ? app.BaseUrl + new Uri(link).PathAndQuery : app.BaseUrl + link); await page.WaitForTimeoutAsync(400); await Snap(page, "Customer", "/consent/{link}", "", "Customer_consent"); }
            });
            await Try("khata", async () =>
            {
                await Go("/Owner/Khata");
                await page.Locator("button:has-text('Start typing')").ClickAsync();
                await page.WaitForTimeoutAsync(900);
                await Snap(page, "Owner", "/Owner/Khata/Review/{id}", "", "Owner_Khata_review");
            });
            await Try("payroll", async () =>
            {
                await Go("/Owner/Payroll");
                await page.Locator("button:has-text('Generate payslips')").ClickAsync();
                await Ask(page);
                await page.WaitForTimeoutAsync(900);
                await Snap(page, "Owner", "/Owner/Payroll", "", "Owner_Payroll_drafts");
            });
            await Try("menu", async () =>
            {
                await Go("/Owner/Dashboard");
                await page.Locator("details.profile > summary").ClickAsync();
                await page.WaitForTimeoutAsync(300);
                await page.ScreenshotAsync(new() { Path = Path.Combine(folder, "img", "Owner_profile_menu.jpg"), Type = ScreenshotType.Jpeg, Quality = 80 });
                await page.Locator("details.profile > summary").ClickAsync();
                await page.Locator("[data-collapse]").ClickAsync();
                await page.WaitForTimeoutAsync(400);
                await page.ScreenshotAsync(new() { Path = Path.Combine(folder, "img", "Owner_collapsed.jpg"), Type = ScreenshotType.Jpeg, Quality = 80 });
                await page.Locator("[data-collapse]").ClickAsync();
            });
            foreach (var url in Owner) await Take(page, "Owner", url);
            // Every report the owner can open.
            await page.GotoAsync(app.BaseUrl + "/Owner/Reports");
            foreach (var key in new[] { "sales-day", "services", "products", "payments", "gst", "branchcompare", "inventory", "aging" }) await Take(page, "Owner", "/Owner/Reports?key=" + key);
            // Billing with something on the bill, and the appointment form.
            await page.GotoAsync(app.BaseUrl + "/Billing");
            var tile = page.Locator("[data-add], .tile, .catalog button, button[data-service], .service-tile").First;
            if (await tile.CountAsync() > 0) { await tile.ClickAsync(); await page.WaitForTimeoutAsync(300); await Snap(page, "Owner", "/Billing (item added)", "A service added to the bill.", "Owner_Billing_item_added"); }
            await page.GotoAsync(app.BaseUrl + "/Appointments");
            var create = page.Locator("text=/New appointment|Book/i").First;
            if (await create.CountAsync() > 0 && await create.IsVisibleAsync()) { await create.ClickAsync(); await page.WaitForTimeoutAsync(400); await Snap(page, "Owner", "/Appointments (new)", "The new appointment form.", "Owner_Appointments_new"); }
        }

        // Staff.
        await using (var context = await Ctx(false))
        {
            var page = await app.SignInAsync(context, "staff@glow-studio.test", "Employee");
            foreach (var url in Staff) await Take(page, "Staff", url);
        }

        // Platform admin.
        await using (var context = await Ctx(false))
        {
            var page = await app.SignInAsync(context, UiFixture.AdminEmail, "SuperAdmin");
            foreach (var url in Admin) await Take(page, "Admin", url);
            await page.GotoAsync(app.BaseUrl + "/SuperAdmin/PlatformReports");
            var reports = await page.EvaluateAsync<string[]>("[...new Set([...document.querySelectorAll('main a[href*=\"key=\"]')].map(a => a.getAttribute('href')))].slice(0, 12)");
            foreach (var href in reports) await Take(page, "Admin", href);
        }

        await File.WriteAllTextAsync(Path.Combine(folder, "capture.json"), JsonSerializer.Serialize(shots, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

        await File.WriteAllLinesAsync(Path.Combine(folder, "problems.txt"), problems);

        // A phone view of three key screens, to show the layout and the menu.
        try { _browser = null; await using var context = await Ctx(true);
        {
            var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
            foreach (var url in new[] { "/Owner/Dashboard", "/Billing", "/Appointments" })
            {
                await page.GotoAsync(app.BaseUrl + url);
                await page.WaitForTimeoutAsync(400);
                await page.ScreenshotAsync(new() { Path = Path.Combine(folder, "img", KeyOf("Phone", url) + ".jpg"), Type = ScreenshotType.Jpeg, Quality = 72 });
            }
        } }
        catch (Exception e) when (e is PlaywrightException or TimeoutException) { /* the phone pictures are a bonus */ }

        Assert.True(shots.Count > 60, $"only {shots.Count} screens captured");
    }
}
