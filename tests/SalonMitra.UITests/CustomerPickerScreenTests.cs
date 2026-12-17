using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>A customer can be found or added right where they are needed, with every detail optional.</summary>
[Collection("ui")]
public class CustomerPickerScreenTests(UiFixture app)
{
    private static async Task TypeNewAsync(ILocator box, string text)
    {
        await box.Locator("[data-pick-q]").FillAsync(text);
        await box.Locator("[data-pick-list] button.new").WaitForAsync();
        await box.Locator("[data-pick-list] button.new").ClickAsync();
    }

    [Fact]
    public async Task An_appointment_a_walk_in_and_a_waiting_list_entry_can_add_a_new_customer_on_the_spot()
    {
        await using var context = await app.ContextAsync(false);
        var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
        var name = "Desk " + Guid.NewGuid().ToString("N")[..5];
        var mobile = "8" + Random.Shared.NextInt64(100000000, 999999999);

        // New appointment with a customer who does not exist yet.
        await page.GotoAsync("/Appointments");
        await page.ClickAsync("[data-modal='#bookDialog']");
        var box = page.Locator("#bookDialog [data-customer-picker]");
        await TypeNewAsync(box, mobile);
        await box.Locator("[data-pick-name]").FillAsync(name);
        await page.Locator("#bookDialog input[name=start]").FillAsync(DateTime.Today.AddDays(3).ToString("yyyy-MM-dd") + "T11:00");
        await page.Locator("#bookDialog input[name=serviceIds]").First.CheckAsync();
        await page.Locator("#bookDialog button.btn-primary").ClickAsync();
        await page.WaitForLoadStateAsync();
        Assert.Empty(await page.Locator(".alert-danger").AllInnerTextsAsync());

        // The same number now finds that customer, and the waiting list takes them without typing anything else.
        await page.GotoAsync("/Waitlist");
        var wait = page.Locator("form[action$='/Waitlist/Add'] [data-customer-picker]");
        await wait.Locator("[data-pick-q]").FillAsync(mobile[4..]);
        await Assertions.Expect(wait.Locator("[data-pick-list] button").First).ToContainTextAsync(name);
        await wait.Locator("[data-pick-list] button").First.ClickAsync();
        await Assertions.Expect(wait.Locator("[data-pick-label]")).ToContainTextAsync(name);
        await page.Locator("form[action$='/Waitlist/Add'] select[name=serviceId]").SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await page.Locator("form[action$='/Waitlist/Add'] button.btn-primary").ClickAsync();
        await page.WaitForLoadStateAsync();
        Assert.Empty(await page.Locator(".alert-danger").AllInnerTextsAsync());

        // A walk-in with only a name typed.
        await page.GotoAsync("/Appointments");
        await page.ClickAsync("[data-modal='#walkDialog']");
        var walk = page.Locator("#walkDialog [data-customer-picker]");
        await TypeNewAsync(walk, "Only Name " + Guid.NewGuid().ToString("N")[..4]);
        await page.Locator("#walkDialog button.btn-primary, #walkDialog form button:not([type=button])").Last.ClickAsync();
        await page.WaitForLoadStateAsync();
        // Whether anyone is free today depends on the time of day; what matters is that the customer was accepted.
        Assert.DoesNotContain("Choose a customer", string.Join(" ", await page.Locator(".alert-danger").AllInnerTextsAsync()));
    }
}
