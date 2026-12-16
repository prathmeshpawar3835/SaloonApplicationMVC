using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>The language switch and the help centre as a person uses them, on a desktop and on a phone.</summary>
[Collection("ui")]
public class LanguageScreenTests(UiFixture app)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Switching_language_translates_the_whole_screen_without_breaking_the_layout(bool phone)
    {
        var folder = Path.Combine(UiFixture.Root, "artifacts", "language", phone ? "phone" : "desktop");
        Directory.CreateDirectory(folder);
        await using var context = await app.ContextAsync(phone);
        var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);

        foreach (var (code, word) in new[] { ("mr", "ग्राहक"), ("hi", "ग्राहक"), ("en", "Customers") })
        {
            await page.GotoAsync(app.BaseUrl + "/lang/" + code + "?returnUrl=/Customers");
            Assert.Equal(code, await page.EvaluateAsync<string>("document.documentElement.lang"));
            Assert.Contains(word, await page.InnerTextAsync("body"));
            var sideways = await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth + 1");
            Assert.False(sideways, $"{code}: page scrolls sideways");
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, $"customers-{code}.png"), FullPage = true });
        }
        Assert.Empty(errors);
    }

    [Fact]
    public async Task The_switcher_is_visible_on_the_sign_in_page_and_changes_it()
    {
        await using var context = await app.ContextAsync(false);
        var page = await context.NewPageAsync();
        await page.GotoAsync(app.BaseUrl + "/Account/Login");
        await page.ClickAsync(".lang-switch >> text=मराठी");
        await page.WaitForURLAsync("**/Account/Login**");
        Assert.Equal("mr", await page.EvaluateAsync<string>("document.documentElement.lang"));
        Assert.DoesNotContain("Forgot password", await page.InnerTextAsync("body"));
    }

    [Fact]
    public async Task The_help_centre_searches_and_opens_answers_in_the_chosen_language()
    {
        await using var context = await app.ContextAsync(true);
        var page = await app.SignInAsync(context, "owner@glow.test", "Owner");
        await page.GotoAsync(app.BaseUrl + "/lang/hi?returnUrl=/Support/Help");
        var all = await page.Locator(".help-item:visible").CountAsync();
        Assert.True(all >= 10, $"only {all} questions");
        await page.FillAsync("[data-help-search]", "बारकोड");
        var shown = await page.Locator(".help-item:visible").CountAsync();
        Assert.InRange(shown, 1, all - 1);
        Assert.True(await page.Locator(".help-item:visible").First.GetAttributeAsync("open") is not null);
        await page.FillAsync("[data-help-search]", "zzzzzz");
        Assert.True(await page.Locator(".help-none").IsVisibleAsync());
        await page.GotoAsync(app.BaseUrl + "/lang/en?returnUrl=/Support/Help");
    }
}
