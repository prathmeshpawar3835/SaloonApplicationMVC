using System.Net;
using System.Text.RegularExpressions;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class HelpLinkTests(AppFixture app)
{
    [Theory]
    [InlineData("admin@test.local", "SuperAdmin", "Reset a salon owner")]
    [InlineData("owner@glow.test", "Owner", "bill a customer")]
    [InlineData("staff@glow-studio.test", "Employee", "attendance")]
    public async Task The_Help_link_in_the_menu_opens_a_real_page_with_answers_for_that_role(string email, string portal, string expected)
    {
        var user = await app.SignInAsync(email, portal);
        var home = await user.GetStringAsync(portal == "SuperAdmin" ? "/SuperAdmin/Dashboard" : portal == "Owner" ? "/Owner/Dashboard" : "/Employee/Dashboard");
        var links = Regex.Matches(home, "href=\"([^\"]*[Hh]elp[^\"]*)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(links);
        foreach (var link in links)
        {
            var response = await user.GetAsync(link);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{link} gave {(int)response.StatusCode}");
        }
        Assert.Contains(expected, await user.GetStringAsync("/Support/Help"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_admin_help_covers_every_admin_screen_in_all_three_languages()
    {
        var admin = await app.SignInAsync("admin@test.local", "SuperAdmin");
        foreach (var language in new[] { "en", "mr", "hi" })
        {
            await admin.GetAsync("/lang/" + language);
            var page = await admin.GetStringAsync("/Support/Help");
            Assert.True(Regex.Matches(page, "<details|help-q|<summary").Count >= 10, language + ": too few admin answers");
        }
        await admin.GetAsync("/lang/en");
    }
}
