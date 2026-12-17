using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>Opens every screen at desktop and phone size. Screenshots go to artifacts/screens.</summary>
[Collection("ui")]
public class ScreenTests(UiFixture app)
{
    public static readonly string[] Owner =
    [
        "/Owner/Dashboard", "/Owner/Branches", "/Owner/Services", "/Owner/Products", "/Owner/Staff", "/Owner/Theme", "/Owner/Suppliers",
        "/Owner/Purchases", "/Owner/Stock", "/Owner/Leave", "/Owner/Payroll", "/Owner/Offers", "/Owner/Accounts", "/Owner/Reports?key=sales-day",
        "/Owner/Marketing", "/Owner/Settings", "/Owner/Settings/Audit", "/Appointments", "/Appointments?view=month", "/Billing", "/Billing/History",
        "/Customers", "/Customers/Ledger/1", "/Owner/Khata", "/GiftCards", "/Owner/Storefront", "/Owner/Storefront?tab=products", "/Owner/Storefront?tab=styles", "/Owner/Storefront?tab=branches", "/Owner/Storefront?tab=banners", "/ShopOrders", "/Waitlist", "/NoShowFees", "/Consents", "/Rebook", "/Owner/Reviews", "/Owner/Insights", "/Owner/Accounting", "/Owner/Attendance", "/Owner/Attendance/Month", "/Owner/Attendance/Shifts", "/Owner/Team", "/Owner/Team/Profile/1", "/Owner/Catalogue", "/Owner/Catalogue/Labels", "/Owner/Stock/Count", "/Customers/Duplicates", "/Account/Sessions", "/Account/Preferences", "/Support/Help", "/Customers/History/1", "/Owner/Services", "/Owner/Products", "/Owner/Accounts", "/Owner/Marketing", "/Owner/Offers", "/Owner/Branches", "/Owner/Subscription", "/Owner/Subscription?planId=2", "/Owner/Setup", "/Notifications", "/Support", "/Security/TwoFactor", "/Account/Password"
    ];
    public static readonly string[] Staff = ["/Employee/Dashboard", "/Employee/Dashboard/Attendance", "/Employee/Dashboard/Pay", "/Employee/Dashboard/Profile"];
    public static readonly string[] Admin = ["/SuperAdmin/Dashboard", "/SuperAdmin/Salons", "/SuperAdmin/Salons/Create", "/SuperAdmin/Plans", "/SuperAdmin/Plans/Edit", "/SuperAdmin/Platform", "/SuperAdmin/System", "/SuperAdmin/Revenue/Reconcile", "/SuperAdmin/Revenue", "/SuperAdmin/Config", "/SuperAdmin/PlatformReports", "/SuperAdmin/SupportAccess?id=1"];
    public static readonly string[] Anonymous = ["/Account/Login", "/Security/Forgot", "/book/glow-studio", "/book/glow-studio/login", "/discover",
        "/shop/glow-studio", "/shop/glow-studio/products", "/shop/glow-studio/services", "/shop/glow-studio/styles", "/shop/glow-studio/cart", "/shop/glow-studio/login"];

    [Fact]
    public async Task Phone_menu_search_filters_links_and_escape_restores_the_menu()
    {
        await using var context = await app.ContextAsync(phone: true);
        var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
        await page.Locator(".topbar button.menu").ClickAsync();
        var filter = page.GetByRole(AriaRole.Searchbox, new() { Name = "Find a page" });
        await filter.FillAsync("inventory");
        var menu = page.Locator("#main-navigation");
        await Assertions.Expect(menu.GetByRole(AriaRole.Link, new() { Name = "Inventory" })).ToBeVisibleAsync();
        await Assertions.Expect(menu.GetByRole(AriaRole.Link, new() { Name = "Appointments", Exact = true })).ToBeHiddenAsync();
        await filter.PressAsync("Escape");
        await Assertions.Expect(filter).ToHaveValueAsync("");
        await Assertions.Expect(menu.GetByRole(AriaRole.Link, new() { Name = "Appointments", Exact = true })).ToBeVisibleAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Every_screen_loads_without_sideways_scrolling_or_script_errors(bool phone)
    {
        var problems = new List<string>();
        var folder = Path.Combine(UiFixture.Root, "artifacts", "screens", phone ? "phone" : "desktop");
        Directory.CreateDirectory(folder);
        foreach (var (email, portal, urls) in new[]
        {
            ("", "", Anonymous), ("owner@glow.test", "Owner", Owner),
            ("staff@glow-studio.test", "Employee", Staff), (UiFixture.AdminEmail, "SuperAdmin", Admin)
        })
        {
            await using var context = await app.ContextAsync(phone);
            var page = email == "" ? await context.NewPageAsync() : await app.SignInAsync(context, email, portal);
            var errors = new List<string>();
            page.Console += (_, m) => { if (m.Type == "error" && !m.Text.Contains("fonts.g")) errors.Add(m.Text); };
            page.PageError += (_, e) => errors.Add(e);
            foreach (var url in urls)
            {
                errors.Clear();
                IResponse? response;
                try { response = await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.Load }); }
                catch (TimeoutException) { problems.Add($"{email} {url}: did not finish loading"); continue; }
                if (response?.Status != 200) problems.Add($"{url}: status {response?.Status}");
                // Anything sticking out past the screen, unless it sits inside a box that scrolls on its own.
                var wide = await page.EvaluateAsync<string>(@"() => {
                    const width = document.documentElement.clientWidth;
                    if (document.documentElement.scrollWidth <= width + 1 && window.innerWidth <= width + 1) return '';
                    const out = [...document.querySelectorAll('main *, header *')].filter(e => e.getBoundingClientRect().right > width + 1
                        && !e.closest('.table-responsive, .sidebar')).slice(0, 4);
                    return `page is ${document.documentElement.scrollWidth}px in ${width}px: ` + out.map(e => e.tagName.toLowerCase() + '.' + e.className).join(', ');
                }");
                if (wide != "") problems.Add($"{url}: {wide}");
                problems.AddRange(errors.Select(e => $"{url}: {e}"));
                var name = url.Trim('/').Replace('/', '_').Replace('?', '_').Replace('=', '_');
                await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name + ".png"), FullPage = true });
            }
        }
        // Also kept on disk, because a page that stalls only now and then is hard to catch from the console.
        await File.WriteAllLinesAsync(Path.Combine(folder, "problems.txt"), problems);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
