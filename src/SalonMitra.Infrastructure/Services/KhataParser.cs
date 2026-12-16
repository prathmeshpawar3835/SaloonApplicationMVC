using System.Globalization;
using System.Text.RegularExpressions;

namespace SalonMitra.Infrastructure.Services;

/// <summary>One line of a khata page after reading: what it says, not yet checked by a person.</summary>
public record ParsedRow(int LineNo, string Raw, string Name, string? Mobile, DateOnly? Date, decimal Amount, bool IsPayment, int Confidence);

/// <summary>
/// Turns the text read from a khata page (or typed rows) into name, mobile, date, amount and due/payment.
/// Paper books are written in English, Marathi and Hindi with Devanagari digits, so digits are normalised first.
/// The result is only ever a suggestion: a person checks every line before it reaches the ledger.
/// </summary>
public static partial class KhataParser
{
    private static readonly string[] PaymentWords =
    [
        "जमा", "मिळाले", "मिळाली", "मिळालेले", "प्राप्त", "भरले", "भरली", "भुगतान", "प्राप्त हुए", "received", "recd", "rcvd", "paid", "payment", "jama", "credit", "cr"
    ];
    private static readonly string[] SkipWords = ["total", "एकूण", "कुल", "grand", "balance c/f", "b/f", "बाकी एकूण", "page", "पान", "पृष्ठ"];
    private static readonly string[] Months = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

    [GeneratedRegex(@"(?<!\d)([6-9]\d{9})(?!\d)")] private static partial Regex Mobile();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})[/\-](\d{1,2})(?:[/\-](\d{2,4}))?(?!\d)")] private static partial Regex NumericDate();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})\.(\d{1,2})\.(\d{2,4})(?!\d)")] private static partial Regex DottedDate();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})\s*(jan|feb|mar|apr|may|jun|jul|aug|sep|oct|nov|dec)[a-z]*\.?(?:\s*,?\s*(\d{2,4}))?", RegexOptions.IgnoreCase)] private static partial Regex WordDate();
    [GeneratedRegex(@"(\d{5})[ \-](\d{5})")] private static partial Regex SplitMobile();
    [GeneratedRegex(@"(?:₹|rs\.?|inr)?\s*(\d{1,3}(?:,\d{2,3})+|\d+)(\.\d{1,2})?\s*(?:/-|/=|-/)?", RegexOptions.IgnoreCase)] private static partial Regex Money();
    [GeneratedRegex(@"[\s\-–—:=|_.,()\[\]{}'""`~*#₹/\\]+")] private static partial Regex Noise();

    public static string Digits(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text) sb.Append(ch is >= '०' and <= '९' ? (char)('0' + (ch - '०')) : ch);
        return sb.ToString();
    }

    public static List<ParsedRow> Parse(string text, DateOnly today, int readerConfidence = 100)
    {
        var rows = new List<ParsedRow>();
        var number = 0;
        foreach (var original in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = Digits(original).Trim();
            if (line.Length < 3 || !line.Any(char.IsDigit)) continue;
            number++;
            var lower = line.ToLowerInvariant();
            if (SkipWords.Any(w => lower.StartsWith(w, StringComparison.Ordinal))) continue;

            line = SplitMobile().Replace(line, "$1$2");
            string? mobile = null;
            if (Mobile().Match(line) is { Success: true } m) { mobile = m.Groups[1].Value; line = line.Remove(m.Index, m.Length).Insert(m.Index, " "); }

            DateOnly? date = null;
            (date, line) = TakeDate(line, today);

            var isPayment = false;
            foreach (var word in PaymentWords.OrderByDescending(w => w.Length))
            {
                var pattern = new Regex(word.All(c => c < 128) ? $@"(?<![a-z]){Regex.Escape(word)}(?![a-z])" : Regex.Escape(word), RegexOptions.IgnoreCase);
                if (pattern.IsMatch(line)) { isPayment = true; line = pattern.Replace(line, " "); }
            }
            if (Regex.IsMatch(line, @"\(\s*-\s*\)")) isPayment = true;

            var amounts = Money().Matches(line).Where(x => x.Success).ToList();
            if (amounts.Count == 0) continue;
            var last = amounts[^1];
            if (!decimal.TryParse(last.Groups[1].Value.Replace(",", "") + last.Groups[2].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount <= 0) continue;

            var name = line.Remove(last.Index, last.Length);
            name = Regex.Replace(name, @"\d+", " ");
            name = Noise().Replace(name, " ").Trim();
            name = Regex.Replace(name, @"^(rs|inr|cr|dr)\b", "", RegexOptions.IgnoreCase).Trim();

            var confidence = readerConfidence;
            if (name.Length == 0) confidence = Math.Min(confidence, 25);
            else if (name.Length < 3) confidence -= 25;
            if (!name.Any(char.IsLetter)) confidence = Math.Min(confidence, 20);
            if (amount >= 100000) confidence -= 30;
            if (amount != Math.Floor(amount)) confidence -= 5;
            if (amounts.Count > 1) confidence -= 10;
            rows.Add(new ParsedRow(number, original.Trim(), name, mobile, date, amount, isPayment, Math.Clamp(confidence, 0, 100)));
        }
        return rows;
    }

    private static (DateOnly?, string) TakeDate(string line, DateOnly today)
    {
        DateOnly? Build(int day, int month, string year)
        {
            if (day is < 1 or > 31 || month is < 1 or > 12) return null;
            var y = today.Year;
            if (year.Length > 0) { y = int.Parse(year); if (y < 100) y += 2000; }
            if (y < 2000 || y > today.Year + 1 || day > DateTime.DaysInMonth(y, month)) return null;
            var date = new DateOnly(y, month, day);
            // A day and month without a year in the future means last year's page.
            if (year.Length == 0 && date > today.AddDays(1)) date = date.AddYears(-1);
            return date;
        }
        var word = WordDate().Match(line);
        if (word.Success && Build(int.Parse(word.Groups[1].Value), Array.IndexOf(Months, word.Groups[2].Value.ToLowerInvariant()) + 1, word.Groups[3].Value) is { } d1)
            return (d1, line.Remove(word.Index, word.Length).Insert(word.Index, " "));
        var dotted = DottedDate().Match(line);
        if (dotted.Success && Build(int.Parse(dotted.Groups[1].Value), int.Parse(dotted.Groups[2].Value), dotted.Groups[3].Value) is { } d2)
            return (d2, line.Remove(dotted.Index, dotted.Length).Insert(dotted.Index, " "));
        var numeric = NumericDate().Match(line);
        if (numeric.Success && Build(int.Parse(numeric.Groups[1].Value), int.Parse(numeric.Groups[2].Value), numeric.Groups[3].Value) is { } d3)
            return (d3, line.Remove(numeric.Index, numeric.Length).Insert(numeric.Index, " "));
        return (null, line);
    }

    /// <summary>How alike two names are, ignoring case, spaces and punctuation: 0 for different, 100 for the same.</summary>
    public static int Similarity(string a, string b)
    {
        static string Clean(string s) => new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        a = Clean(a); b = Clean(b);
        if (a.Length == 0 || b.Length == 0) return 0;
        if (a == b) return 100;
        if (a.Length >= 4 && b.Length >= 4 && (a.Contains(b) || b.Contains(a))) return 85;
        var distance = Distance(a, b);
        var longest = Math.Max(a.Length, b.Length);
        return Math.Max(0, 100 - distance * 100 / longest);
    }

    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var previous = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var keep = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), previous + (a[i - 1] == b[j - 1] ? 0 : 1));
                previous = keep;
            }
        }
        return row[b.Length];
    }
}
