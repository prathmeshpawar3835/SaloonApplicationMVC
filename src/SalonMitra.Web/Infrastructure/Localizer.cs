using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

/// <summary>
/// Translates the fixed wording of every page into Marathi or Hindi. Phrases come from Resources/lang/{code}.json
/// (English phrase to translation; a phrase may hold {0}, {1} for values that change). Names, amounts and dates a person typed or
/// the system computed are left alone, apart from month names.
/// </summary>
public static partial class Localizer
{
    public const string Cookie = "sm_lang";
    public static readonly string[] Codes = ["en", "mr", "hi"];

    private sealed record Pattern(Regex Match, string Replacement);
    private static readonly Dictionary<string, Dictionary<string, string>> Exact = new();
    private static readonly Dictionary<string, List<Pattern>> Patterns = new();
    private static readonly Dictionary<string, Dictionary<string, string>> Lower = new();
    /// <summary>Phrases seen with no translation, kept only when Localization:LogMissing is on, to find gaps while testing.</summary>
    public static readonly ConcurrentDictionary<string, int> Missing = new();
    public static bool LogMissing { get; set; }

    private static readonly string[] MonthsEn = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    private static readonly Dictionary<string, string[]> Months = new()
    {
        ["mr"] = ["जाने", "फेब्रु", "मार्च", "एप्रिल", "मे", "जून", "जुलै", "ऑग", "सप्टें", "ऑक्टो", "नोव्हें", "डिसें"],
        ["hi"] = ["जन", "फ़र", "मार्च", "अप्रैल", "मई", "जून", "जुल", "अग", "सित", "अक्तू", "नव", "दिस"]
    };
    private static readonly Dictionary<string, string[]> Days = new()
    {
        ["mr"] = ["सोम", "मंगळ", "बुध", "गुरु", "शुक्र", "शनि", "रवि"],
        ["hi"] = ["सोम", "मंगल", "बुध", "गुरु", "शुक्र", "शनि", "रवि"]
    };
    private static readonly string[] DaysEn = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

    public static void Load(string folder)
    {
        foreach (var code in Codes.Where(c => c != "en"))
        {
            var file = Path.Combine(folder, $"{code}.json");
            if (!File.Exists(file)) continue;
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file, Encoding.UTF8)) ?? [];
            var exact = new Dictionary<string, string>(StringComparer.Ordinal);
            var patterns = new List<Pattern>();
            foreach (var (en, local) in map)
            {
                if (string.IsNullOrWhiteSpace(local)) continue;
                if (!PlaceHolder().IsMatch(en)) { exact[en] = local; continue; }
                var regex = "^" + PlaceHolder().Replace(Regex.Escape(en).Replace("\\{", "{"), m => "(?<p" + m.Groups[1].Value + ">.+?)") + "$";
                patterns.Add(new Pattern(new Regex(regex, RegexOptions.Compiled | RegexOptions.CultureInvariant),
                    PlaceHolder().Replace(local, m => "${p" + m.Groups[1].Value + "}")));
            }
            Exact[code] = exact;
            Patterns[code] = patterns;
            var lower = new Dictionary<string, string>();
            foreach (var (en, local) in exact) lower.TryAdd(en.ToLowerInvariant(), local);
            Lower[code] = lower;
        }
    }

    [GeneratedRegex(@"\{(\d)\}")] private static partial Regex PlaceHolder();
    [GeneratedRegex("""<(?:script|style|textarea)\b[\s\S]*?</(?:script|style|textarea)\s*>|<!--[\s\S]*?-->|<(?:[^>"']|"[^"]*"|'[^']*')*>|[^<]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Parts();
    [GeneratedRegex(@"(?<=\s)(placeholder|title|aria-label|alt|data-confirm)=""([^""]*)""")] private static partial Regex Attributes();
    [GeneratedRegex(@"\b(\d{1,2}) (Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\b")] private static partial Regex DayMonth();
    [GeneratedRegex(@"\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)t? (\d{1,2}|\d{4})\b")] private static partial Regex MonthDay();
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();

    public static string? Translate(string text, string language)
    {
        if (language == "en" || !Exact.TryGetValue(language, out var exact)) return null;
        var key = Spaces().Replace(text, " ").Trim();
        if (key.Length == 0) return null;
        if (exact.TryGetValue(key, out var found)) return found;
        foreach (var p in Patterns[language])
        {
            var m = p.Match.Match(key);
            if (!m.Success) continue;
            // A captured value that is itself a phrase is translated too (for example a status or a category).
            return Regex.Replace(p.Replacement, @"\$\{p(\d)\}", g => { var value = m.Groups["p" + g.Groups[1].Value].Value; return Translate(value, language) ?? value; });
        }
        // Same words in another letter case, such as "light" for "Light" or "appointments" for "Appointments".
        if (Lower.TryGetValue(language, out var lower) && lower.TryGetValue(key.ToLowerInvariant(), out var cased)) return cased;
        foreach (var separator in new[] { " · ", " | ", " - ", ", " })
        {
            if (!key.Contains(separator)) continue;
            var parts = key.Split(separator);
            var done = parts.Select(part => Translate(part, language) ?? part).ToArray();
            if (!done.SequenceEqual(parts)) return string.Join(separator, done);
        }
        return null;
    }

    private static readonly string[] MonthsFullEn = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    private static readonly string[] DaysFullEn = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
    private static readonly Dictionary<string, string[]> MonthsFull = new()
    {
        ["mr"] = ["जानेवारी", "फेब्रुवारी", "मार्च", "एप्रिल", "मे", "जून", "जुलै", "ऑगस्ट", "सप्टेंबर", "ऑक्टोबर", "नोव्हेंबर", "डिसेंबर"],
        ["hi"] = ["जनवरी", "फ़रवरी", "मार्च", "अप्रैल", "मई", "जून", "जुलाई", "अगस्त", "सितंबर", "अक्टूबर", "नवंबर", "दिसंबर"]
    };
    private static readonly Dictionary<string, string[]> DaysFull = new()
    {
        ["mr"] = ["सोमवार", "मंगळवार", "बुधवार", "गुरुवार", "शुक्रवार", "शनिवार", "रविवार"],
        ["hi"] = ["सोमवार", "मंगलवार", "बुधवार", "गुरुवार", "शुक्रवार", "शनिवार", "रविवार"]
    };
    // Words that follow a number: "30 min", "3 left", "∞ branches".
    private static readonly Dictionary<string, Dictionary<string, string>> Units = new()
    {
        ["mr"] = new() { ["min"] = "मिनिटे", ["days"] = "दिवस", ["day"] = "दिवस", ["hours"] = "तास", ["hour"] = "तास", ["h"] = "तास", ["left"] = "शिल्लक", ["branches"] = "शाखा", ["branch"] = "शाखा", ["staff"] = "कर्मचारी", ["customers"] = "ग्राहक", ["appointments"] = "भेटी", ["invoices"] = "बिले", ["off"] = "सूट", ["points"] = "पॉइंट्स" },
        ["hi"] = new() { ["min"] = "मिनट", ["days"] = "दिन", ["day"] = "दिन", ["hours"] = "घंटे", ["hour"] = "घंटा", ["h"] = "घंटे", ["left"] = "शेष", ["branches"] = "शाखाएँ", ["branch"] = "शाखा", ["staff"] = "कर्मचारी", ["customers"] = "ग्राहक", ["appointments"] = "अपॉइंटमेंट", ["invoices"] = "बिल", ["off"] = "छूट", ["points"] = "पॉइंट्स" }
    };
    private static readonly Dictionary<string, (string Am, string Pm)> Meridiem = new() { ["mr"] = ("म.पू.", "म.उ."), ["hi"] = ("पूर्वाह्न", "अपराह्न") };

    [GeneratedRegex(@"\b(\d{1,2} )?(January|February|March|April|June|July|August|September|October|November|December)\b( \d{4})?")] private static partial Regex FullMonth();
    [GeneratedRegex(@"\b(\d{1,2} )May\b|\bMay( \d{1,4})\b")] private static partial Regex FullMay();
    [GeneratedRegex(@"\b(Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday)\b")] private static partial Regex FullDay();
    [GeneratedRegex(@"(?<=‹ )(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\b|\b(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)(?= ›)")] private static partial Regex NavMonth();
    [GeneratedRegex(@"(\d{1,2}:\d{2}) (AM|PM)\b")] private static partial Regex Clock();
    [GeneratedRegex(@"(?<=[\d∞%]) (min|days|day|hours|hour|h|left|branches|branch|staff|customers|appointments|invoices|off|points)\b")] private static partial Regex Unit();

    /// <summary>Month and day names, clock times and "30 min" style units inside text that is otherwise a value.</summary>
    private static string Months_(string text, string language)
    {
        if (!Months.TryGetValue(language, out var names)) return text;
        var full = MonthsFull[language];
        text = FullMonth().Replace(text, m => m.Groups[1].Value + full[Array.IndexOf(MonthsFullEn, m.Groups[2].Value)] + m.Groups[3].Value);
        text = FullMay().Replace(text, m => m.Groups[1].Success ? m.Groups[1].Value + full[4] : full[4] + m.Groups[2].Value);
        text = FullDay().Replace(text, m => DaysFull[language][Array.IndexOf(DaysFullEn, m.Value)]);
        text = DayMonth().Replace(text, m => m.Groups[1].Value + " " + names[Array.IndexOf(MonthsEn, m.Groups[2].Value)]);
        text = MonthDay().Replace(text, m => names[Array.IndexOf(MonthsEn, m.Groups[1].Value)] + " " + m.Groups[2].Value);
        text = NavMonth().Replace(text, m => names[Array.IndexOf(MonthsEn, m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)]);
        text = Clock().Replace(text, m => m.Groups[1].Value + " " + (m.Groups[2].Value == "AM" ? Meridiem[language].Am : Meridiem[language].Pm));
        return Unit().Replace(text, m => " " + Units[language][m.Groups[1].Value]);
    }

    private static string Text(string run, string language)
    {
        var lead = run[..(run.Length - run.TrimStart().Length)];
        var trail = run[run.TrimEnd().Length..];
        var core = run.Trim();
        if (core.Length == 0) return run;
        var decoded = WebUtility.HtmlDecode(core);
        var translated = Translate(decoded, language);
        var shown = Months_(translated ?? decoded, language);
        if (Days.TryGetValue(language, out var dayNames) && Array.IndexOf(DaysEn, decoded) is >= 0 and var d) shown = dayNames[d];
        if (shown == decoded)
        {
            if (LogMissing && translated is null && decoded.Any(char.IsAsciiLetter) && decoded.Length > 1 && decoded.Length < 220) Missing.AddOrUpdate(decoded, 1, (_, n) => n + 1);
            return run;
        }
        translated = shown;
        return lead + WebUtility.HtmlEncode(translated).Replace("&#39;", "'") + trail;
    }

    public static string TranslateHtml(string html, string language)
    {
        if (!Exact.ContainsKey(language)) return html;
        return Parts().Replace(html, m =>
        {
            var v = m.Value;
            if (v[0] != '<') return Text(v, language);
            if (v.StartsWith("<script", StringComparison.OrdinalIgnoreCase) || v.StartsWith("<style", StringComparison.OrdinalIgnoreCase) || v.StartsWith("<!--")) return v;
            if (v.StartsWith("<textarea", StringComparison.OrdinalIgnoreCase)) return v;
            if (!v.Contains('=')) return v;
            return Attributes().Replace(v, a =>
            {
                var t = Translate(WebUtility.HtmlDecode(a.Groups[2].Value), language);
                return t is null ? a.Value : $"{a.Groups[1].Value}=\"{WebUtility.HtmlEncode(t)}\"";
            });
        });
    }
}

/// <summary>Rewrites HTML pages into the chosen language after they are rendered.</summary>
public class TranslationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var language = Prefs.Current.Language;
        var path = context.Request.Path.Value ?? "";
        if (language == "en" || path.Contains('.') || path.StartsWith("/hubs") || path.StartsWith("/files") || path.StartsWith("/jobs") || path.StartsWith("/health"))
        {
            await next(context);
            return;
        }
        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try { await next(context); }
        finally { context.Response.Body = original; }

        buffer.Position = 0;
        if (context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true && buffer.Length > 0)
        {
            var html = Localizer.TranslateHtml(Encoding.UTF8.GetString(buffer.ToArray()), language);
            var bytes = Encoding.UTF8.GetBytes(html);
            context.Response.ContentLength = bytes.Length;
            await original.WriteAsync(bytes);
        }
        else await buffer.CopyToAsync(original);
    }
}
