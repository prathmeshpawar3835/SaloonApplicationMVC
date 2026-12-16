using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

public class KhataParserTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Fact]
    public void Reads_name_mobile_date_and_amount_from_an_english_line()
    {
        var row = Assert.Single(KhataParser.Parse("12/03/2026  Asha Patil 98765 43210  Rs. 1,500/-", Today));
        Assert.Equal("Asha Patil", row.Name);
        Assert.Equal("9876543210", row.Mobile);
        Assert.Equal(new DateOnly(2026, 3, 12), row.Date);
        Assert.Equal(1500m, row.Amount);
        Assert.False(row.IsPayment);
    }

    [Fact]
    public void Reads_devanagari_digits_and_marathi_payment_words()
    {
        var rows = KhataParser.Parse("सुनीता शिंदे  ५००\nसुनीता शिंदे जमा २००", Today);
        Assert.Equal(2, rows.Count);
        Assert.Equal(500m, rows[0].Amount);
        Assert.False(rows[0].IsPayment);
        Assert.Equal(200m, rows[1].Amount);
        Assert.True(rows[1].IsPayment);
        Assert.Equal("सुनीता शिंदे", rows[1].Name);
    }

    [Theory]
    [InlineData("Ravi Kale paid 300", true)]
    [InlineData("Ravi Kale received 300", true)]
    [InlineData("Ravi Kale 300 (-)", true)]
    [InlineData("Ravi Kale 300", false)]
    [InlineData("Priya Kapoor 300", false)] // "paid"-like letters inside names must not count
    public void Tells_payments_from_dues(string line, bool payment) => Assert.Equal(payment, Assert.Single(KhataParser.Parse(line, Today)).IsPayment);

    [Fact]
    public void Skips_totals_and_lines_without_an_amount_and_flags_doubtful_lines()
    {
        var rows = KhataParser.Parse("Khata of Asha\nTotal 5000\n\nAsha 120\n450", Today);
        Assert.Equal(2, rows.Count);
        Assert.Equal("Asha", rows[0].Name);
        Assert.True(rows[1].Confidence <= 25, "a line with no name must be marked doubtful");
    }

    [Fact]
    public void A_day_and_month_without_a_year_in_the_future_means_last_year()
    {
        Assert.Equal(new DateOnly(2025, 12, 28), Assert.Single(KhataParser.Parse("28/12 Meena 100", Today)).Date);
        Assert.Equal(new DateOnly(2026, 1, 5), Assert.Single(KhataParser.Parse("5 Jan Meena 100", Today)).Date);
    }

    [Theory]
    [InlineData("Asha Patil", "asha patil", 100)]
    [InlineData("Asha Patil", "Asha Patel", 90)]
    [InlineData("Asha", "Raj", 0)]
    public void Name_similarity_forgives_small_spelling_differences(string a, string b, int atLeast)
    {
        var score = KhataParser.Similarity(a, b);
        if (atLeast == 0) Assert.True(score < 60); else Assert.True(score >= atLeast - 10, $"score {score}");
    }
}
