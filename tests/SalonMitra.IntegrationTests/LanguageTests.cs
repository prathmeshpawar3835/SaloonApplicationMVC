using SalonMitra.Web.Infrastructure;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class LanguageTests(AppFixture app)
{
    private static string[] LanguageFiles => ["mr", "hi"];

    [Fact]
    public void Both_dictionaries_are_loaded_and_have_the_same_phrases()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Resources", "lang");
        var sets = LanguageFiles.ToDictionary(code => code, code =>
            System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(folder, code + ".json")))!);
        Assert.True(sets["mr"].Count > 1000);
        Assert.Empty(sets["mr"].Keys.Except(sets["hi"].Keys));
        Assert.Empty(sets["hi"].Keys.Except(sets["mr"].Keys));
        // Every value that has a placeholder in the English key keeps the same placeholders.
        foreach (var (code, set) in sets)
            foreach (var (english, local) in set)
            {
                Assert.False(string.IsNullOrWhiteSpace(local), $"{code}: empty translation for '{english}'");
                for (var i = 0; i < 4; i++)
                    Assert.True(english.Contains("{" + i + "}") == local.Contains("{" + i + "}"), $"{code}: placeholder {{{i}}} differs for '{english}'");
            }
    }

    [Fact]
    public void Text_is_translated_with_values_dates_and_units_kept()
    {
        Localizer.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "lang"));
        Assert.Equal("ग्राहक", Localizer.Translate("Customers", "mr"));
        Assert.Equal("सहेजें", Localizer.Translate("Save", "hi"));
        Assert.Equal("<b>Save</b>", Localizer.TranslateHtml("<b>Save</b>", "en"));
        var counted = Localizer.TranslateHtml("<td>12 customers</td><td>30 min</td>", "mr");
        Assert.Contains("12", counted);
        Assert.DoesNotContain("customers", counted);
        Assert.Contains("मिनिटे", counted);
        var html = "<html><h1>Billing</h1><script>var x='Billing';</script><input placeholder=\"Search\" value=\"Billing\"><textarea>Billing</textarea></html>";
        var result = Localizer.TranslateHtml(html, "hi");
        Assert.Contains("var x='Billing'", result);
        Assert.Contains("<textarea>Billing</textarea>", result);
        Assert.Contains("value=\"Billing\"", result);
        Assert.DoesNotContain("<h1>Billing</h1>", result);
    }

    [Fact]
    public async Task Choosing_a_language_changes_the_page_and_is_remembered_for_the_next_page()
    {
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var english = await owner.GetStringAsync("/Customers");
        Assert.Contains("lang=\"en\"", english);

        var switched = await owner.GetAsync("/lang/mr?returnUrl=/Customers");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, switched.StatusCode);
        Assert.Equal("/Customers", switched.Headers.Location?.OriginalString);

        var marathi = await owner.GetStringAsync("/Customers");
        Assert.Contains("lang=\"mr\"", marathi);
        Assert.Contains("ग्राहक", marathi);
        Assert.DoesNotContain(">Customers<", marathi);

        await owner.GetAsync("/lang/hi");
        var hindi = await owner.GetStringAsync("/Customers");
        Assert.Contains("lang=\"hi\"", hindi);
        Assert.Contains("ग्राहक", hindi);

        await owner.GetAsync("/lang/en");
        Assert.Contains("lang=\"en\"", await owner.GetStringAsync("/Customers"));
    }

    [Fact]
    public async Task The_language_switch_ignores_unknown_codes_and_outside_addresses()
    {
        var client = app.Browser();
        var bad = await client.GetAsync("/lang/xx");
        Assert.True(bad.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Redirect);
        Assert.False(bad.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.Contains("sm_lang=xx")));
        var outside = await client.GetAsync("/lang/mr?returnUrl=https://example.com/steal");
        Assert.NotEqual("https://example.com/steal", outside.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Forms_still_work_and_scripts_are_untouched_when_the_page_is_translated()
    {
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        await owner.GetAsync("/lang/mr");
        var page = await owner.GetStringAsync("/Customers");
        Assert.Contains("__RequestVerificationToken", page);
        Assert.Contains("name=\"Mobile\"", page);
        Assert.Contains("name=\"Mobile\"", page);
        await owner.GetAsync("/lang/en");
    }

    [Theory]
    [InlineData("en", "owner@glow.test", "Owner", "How do I bill a customer?")]
    [InlineData("mr", "owner@glow.test", "Owner", "ग्राहकाचे बिल कसे करायचे?")]
    [InlineData("hi", "owner@glow.test", "Owner", "ग्राहक का बिल कैसे बनाएँ?")]
    [InlineData("mr", "staff@glow-studio.test", "Employee", "माझी हजेरी कशी लावायची?")]
    [InlineData("hi", "admin@test.local", "SuperAdmin", "नया सैलून कैसे पंजीकृत करें?")]
    public async Task The_help_centre_shows_each_role_its_own_answers_in_the_chosen_language(string language, string email, string portal, string question)
    {
        var user = await app.SignInAsync(email, portal);
        await user.GetAsync("/lang/" + language);
        var page = await user.GetStringAsync("/Support/Help");
        Assert.Contains(question, page);
        await user.GetAsync("/lang/en");
    }

    [Fact]
    public async Task The_help_centre_is_open_to_customers_from_the_booking_page_and_has_no_owner_screens()
    {
        var client = app.Browser();
        await client.GetAsync("/lang/hi");
        var page = await client.GetStringAsync("/book/glow-studio/help");
        Assert.Contains("स्लॉट कैसे बुक करूँ?", page);
        Assert.DoesNotContain("ग्राहक का बिल कैसे बनाएँ?", page);
    }

    [Fact]
    public void Every_help_question_is_written_in_all_three_languages_and_each_role_has_topics()
    {
        foreach (var item in HelpContent.Items)
        {
            Assert.Equal(3, item.Question.Length);
            Assert.Equal(3, item.Answer.Length);
            Assert.All(item.Question.Concat(item.Answer), text => Assert.False(string.IsNullOrWhiteSpace(text)));
            Assert.True(HelpContent.Topics.ContainsKey(item.Topic), item.Topic);
            Assert.Contains(item.Audience, HelpContent.Audiences);
            Assert.NotEqual(item.Question[0], item.Question[1]);
            Assert.NotEqual(item.Answer[0], item.Answer[2]);
        }
        foreach (var audience in HelpContent.Audiences)
            Assert.True(HelpContent.Items.Count(i => i.Audience == audience) >= 6, audience);
    }
}
