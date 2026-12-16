using Microsoft.Playwright;

namespace SalonMitra.UITests;

/// <summary>Both sign-in screens at three sizes, and the show-password button.</summary>
[Collection("ui")]
public class LoginScreenTests(UiFixture app)
{
    [Theory]
    [InlineData(1366, 800)]
    [InlineData(820, 1100)]
    [InlineData(375, 740)]
    public async Task Sign_in_screens_fit_and_the_password_can_be_shown(int width, int height)
    {
        await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height } });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        page.PageError += (_, e) => errors.Add(e);
        page.Console += (_, m) => { if (m.Type == "error" && !m.Text.Contains("fonts.g")) errors.Add(m.Text); };
        var folder = Path.Combine(UiFixture.Root, "artifacts", "login");
        Directory.CreateDirectory(folder);
        foreach (var (path, name) in new[] { ("/Account/Login?portal=Owner", "staff"), ("/shop/glow-studio/login", "customer") })
        {
            await page.GotoAsync(path, new() { WaitUntil = WaitUntilState.NetworkIdle });
            await page.EvaluateAsync("() => { const d = document.getElementById('branch-dialog'); if (d?.open) d.close(); }");
            await page.WaitForTimeoutAsync(900);   // let the entrance animation finish
            var over = await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > document.documentElement.clientWidth + 1");
            Assert.False(over, $"{name} scrolls sideways at {width}");
            // The highlight lines beside the form have to be readable on wide screens once the entrance is over.
            if (width >= 768)
            {
                var lines = await page.EvaluateAsync<string>("() => [...document.querySelectorAll('aside li')].map(l => { const c = getComputedStyle(l); return [c.opacity, c.display, c.visibility, c.color, Math.round(l.getBoundingClientRect().height), l.innerText].join('|'); }).join(';')");
                Assert.True(lines.Split(';').Length == 3 && lines.Split(';').All(l => l.StartsWith("1|flex|visible")), name + ": " + lines);
            }
            var password = page.Locator("input[name=password i]:visible").First;
            await password.FillAsync("secret");
            await page.Locator("[data-reveal]:visible").First.ClickAsync();
            Assert.Equal("text", await password.GetAttributeAsync("type"));
            await page.Locator("[data-reveal]:visible").First.ClickAsync();
            Assert.Equal("password", await password.GetAttributeAsync("type"));
            await password.FillAsync("");
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, $"{name}-{width}.png"), FullPage = true });
        }
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }
}
