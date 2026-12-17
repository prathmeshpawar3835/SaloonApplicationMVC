using Microsoft.Playwright;

namespace SalonMitra.UITests;

[Collection("ui")]
public class DiscoveryTests(UiFixture app)
{
    [Fact]
    public async Task Mobile_directory_filters_lists_and_saves_public_salons_on_this_device()
    {
        await using var ownerContext = await app.ContextAsync(false);
        var owner = await app.SignInAsync(ownerContext, "owner@glow.test", "Owner");
        await owner.GotoAsync("/Owner/Settings");
        var optIn = owner.Locator("[name=ListInDirectory]");
        var original = await optIn.IsCheckedAsync();
        async Task SetListing(bool enabled)
        {
            await owner.GotoAsync("/Owner/Settings");
            await optIn.SetCheckedAsync(enabled);
            await optIn.Locator("xpath=ancestor::form").Locator("button[type=submit], button:not([type])").Last.ClickAsync();
            await owner.WaitForLoadStateAsync();
        }
        await SetListing(true);
        try
        {
            await using var browser = await app.ContextAsync(true);
            var page = await browser.NewPageAsync();
            await page.GotoAsync("/discover?q=Glow");
            var first = page.Locator(".salon-result").First;
            await first.WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await first.Locator("[data-save]").ClickAsync();
            Assert.Equal("true", await first.Locator("[data-save]").GetAttributeAsync("aria-pressed"));
            await page.ReloadAsync();
            await page.Locator("[data-saved]").ClickAsync();
            Assert.Equal("true", await first.Locator("[data-save]").GetAttributeAsync("aria-pressed"));
            Assert.StartsWith("/book/glow-studio?branchId=", await first.GetByText("View and book").GetAttributeAsync("href"));
            Assert.False(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > innerWidth + 1"));
        }
        finally { await SetListing(original); }
    }
}
