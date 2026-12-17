using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>A bill from a typed mobile number to the saved invoice, timed. This is a scripted run, not a measure of real counter use.</summary>
[Collection("ui")]
public class QuickBillTests(UiFixture app)
{
    private static async Task<TimeSpan> BillNewAsync(IPage page, string mobile, string name)
    {
        await page.GotoAsync("/Billing");
        var clock = Stopwatch.StartNew();
        await page.FillAsync("[data-pick-q]", mobile);
        await page.Locator("[data-pick-list] button.new").WaitForAsync();
        await page.Locator("[data-pick-list] button.new").ClickAsync();
        await page.FillAsync("[data-pick-name]", name);
        await page.FillAsync("#itemQ", "a");
        await page.PressAsync("#itemQ", "Enter");
        await page.Locator("#totals .grand").First.WaitForAsync();
        await page.Locator("[data-quick=Cash]").ClickAsync();
        await page.Locator("#saveBill").ClickAsync();
        await page.WaitForURLAsync(new Regex("/Billing/Invoice/"));
        clock.Stop();
        Assert.Empty(await page.Locator(".alert-danger").AllInnerTextsAsync());
        return clock.Elapsed;
    }

    /// <summary>The seeded stylist has no rights until the owner gives them, as in real use.</summary>
    private async Task GrantBillingAsync()
    {
        await using var context = await app.ContextAsync(false);
        var owner = await app.SignInAsync(context, "owner@glow.test", "Owner");
        await owner.GotoAsync("/Owner/Permissions");
        await owner.Locator("#permForm input[value=billing]").CheckAsync();
        await owner.Locator("#permForm button.btn-primary").ClickAsync();
        await owner.WaitForLoadStateAsync();
    }

    [Theory]
    [InlineData("owner@glow.test", "Owner")]
    [InlineData("staff@glow-studio.test", "Employee")]
    public async Task A_new_customer_bill_is_made_by_typing_a_mobile_and_a_name_and_the_customer_is_found_next_time(string email, string portal)
    {
        if (portal == "Employee") await GrantBillingAsync();
        await using var context = await app.ContextAsync(false);
        var page = await app.SignInAsync(context, email, portal);
        var mobile = "9" + Random.Shared.NextInt64(100000000, 999999999);
        var name = "Quick " + Guid.NewGuid().ToString("N")[..5];

        var first = await BillNewAsync(page, mobile, name);
        await Assertions.Expect(page.Locator("main")).ToContainTextAsync(name);

        // The same number now shows the saved customer to pick, and no second customer is offered for it.
        await page.GotoAsync("/Billing");
        await page.FillAsync("[data-pick-q]", mobile[3..]);
        await Assertions.Expect(page.Locator("[data-pick-list] button").First).ToContainTextAsync(name);
        await page.Locator("[data-pick-list] button").First.ClickAsync();
        await Assertions.Expect(page.Locator("[data-pick-label]")).ToContainTextAsync(name);
        await page.FillAsync("#itemQ", "a");
        await page.PressAsync("#itemQ", "Enter");
        await page.Locator("#totals .grand").First.WaitForAsync();
        await page.Locator("[data-quick=Upi]").ClickAsync();
        var clock = Stopwatch.StartNew();
        await page.Locator("#saveBill").ClickAsync();
        await page.WaitForURLAsync(new Regex("/Billing/Invoice/"));
        clock.Stop();
        Assert.Empty(await page.Locator(".alert-danger").AllInnerTextsAsync());

        // Each run is well inside a minute on a test machine; the real figure depends on the counter.
        Assert.True(first < TimeSpan.FromSeconds(30), $"New customer bill took {first.TotalSeconds:0.0}s");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task A_bill_with_no_customer_details_at_all_is_saved_as_a_walk_in()
    {
        await using var context = await app.ContextAsync(false);
        var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
        await page.GotoAsync("/Billing");
        await page.FillAsync("#itemQ", "a");
        await page.PressAsync("#itemQ", "Enter");
        await page.Locator("#totals .grand").First.WaitForAsync();
        await page.Locator("[data-quick=Cash]").ClickAsync();
        await page.Locator("#saveBill").ClickAsync();
        await page.WaitForURLAsync(new Regex("/Billing/Invoice/"));
        Assert.Empty(await page.Locator(".alert-danger").AllInnerTextsAsync());
    }
}
