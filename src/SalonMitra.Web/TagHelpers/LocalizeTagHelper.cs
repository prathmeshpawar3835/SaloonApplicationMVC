using System.Globalization;
using System.Net;
using System.Resources;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Razor.TagHelpers;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.TagHelpers;

/// <summary>
/// Translates the fixed wording of headings, labels, buttons and menus into the salon's language using
/// Resources/Text.*.resx. Only whole phrases found there change; names and amounts are left alone.
/// </summary>
[HtmlTargetElement("h1"), HtmlTargetElement("h2"), HtmlTargetElement("th"), HtmlTargetElement("label"), HtmlTargetElement("button")]
[HtmlTargetElement("summary"), HtmlTargetElement("a"), HtmlTargetElement("span"), HtmlTargetElement("option", Attributes = "value")]
public partial class LocalizeTagHelper : TagHelper
{
    private static readonly ResourceManager Resources = new("SalonMitra.Web.Resources.Text", typeof(LocalizeTagHelper).Assembly);

    // Run after the built-in helpers so their attributes are already in place.
    public override int Order => 1000;

    [GeneratedRegex(@"(?<=^|>)[^<>]+(?=<|$)")]
    private static partial Regex TextRuns();

    public static string Translate(string text, string language) =>
        language == "en" ? text : Resources.GetString(text, CultureInfo.GetCultureInfo(language)) ?? text;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var language = Prefs.Current.Language;
        if (language == "en") return;
        var content = output.Content.IsModified ? output.Content.GetContent() : (await output.GetChildContentAsync()).GetContent();
        var changed = TextRuns().Replace(content, run =>
        {
            var trimmed = run.Value.Trim();
            if (trimmed.Length == 0) return run.Value;
            var translated = Translate(WebUtility.HtmlDecode(trimmed), language);
            return translated == WebUtility.HtmlDecode(trimmed) ? run.Value : run.Value.Replace(trimmed, WebUtility.HtmlEncode(translated));
        });
        output.Content.SetHtmlContent(changed);
    }
}
