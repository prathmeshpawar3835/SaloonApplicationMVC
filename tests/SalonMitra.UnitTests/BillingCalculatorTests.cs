using SalonMitra.Application.BusinessLogic;

namespace SalonMitra.UnitTests;

public class BillingCalculatorTests
{
    [Fact]
    public void Adds_gst_on_top_when_prices_exclude_tax()
    {
        var r = BillingCalculator.Calculate([new(2, 300, 0, 18)], 0, pricesIncludeTax: false);
        Assert.Equal((600m, 54m, 54m, 708m), (r.Taxable, r.Cgst, r.Sgst, r.Total));
    }

    [Fact]
    public void Extracts_gst_when_prices_include_tax()
    {
        var r = BillingCalculator.Calculate([new(1, 118, 0, 18)], 0, pricesIncludeTax: true);
        Assert.Equal((100m, 18m, 118m), (r.Taxable, r.Cgst + r.Sgst, r.Total));
    }

    [Fact]
    public void Shares_the_bill_discount_exactly_and_taxes_the_reduced_amount()
    {
        var r = BillingCalculator.Calculate([new(1, 100, 0, 18), new(1, 100, 0, 18), new(1, 100, 0, 18)], 100, false);
        Assert.Equal(100m, r.Discount);
        Assert.Equal(200m, r.Taxable);
        Assert.Equal(r.Lines.Sum(l => l.Total), r.Total);
    }

    [Fact]
    public void Handles_a_fully_discounted_bill()
    {
        var r = BillingCalculator.Calculate([new(1, 50, 50, 18), new(1, 100, 0, 18)], 100, false);
        Assert.Equal(0m, r.Total);
    }

    [Theory]
    [InlineData(0, 100, 0, 0)]
    [InlineData(1, -1, 0, 0)]
    [InlineData(1, 100, 101, 0)]
    [InlineData(1, 100, 0, 101)]
    public void Rejects_impossible_bills(decimal quantity, decimal price, decimal lineDiscount, decimal billDiscount) =>
        Assert.Throws<ArgumentException>(() => BillingCalculator.Calculate([new(quantity, price, lineDiscount, 18)], billDiscount, false));
}

public class RuleTests
{
    private static readonly DateOnly Start = new(2026, 1, 1), End = new(2026, 1, 31);

    [Theory]
    [InlineData(1, 31, SubscriptionState.Active)]
    [InlineData(2, 5, SubscriptionState.Grace)]
    [InlineData(2, 6, SubscriptionState.Expired)]
    public void Subscription_moves_from_active_to_grace_to_expired(int month, int day, SubscriptionState expected) =>
        Assert.Equal(expected, SubscriptionRules.State(Start, End, 5, new DateOnly(2026, month, day)));

    [Fact]
    public void Lifetime_never_expires_and_missing_is_none()
    {
        Assert.Equal(SubscriptionState.Active, SubscriptionRules.State(Start, null, 0, new DateOnly(2099, 1, 1)));
        Assert.Equal(SubscriptionState.None, SubscriptionRules.State(null, null, 0, Start));
    }

    [Fact]
    public void Back_to_back_bookings_do_not_overlap()
    {
        var t = new DateTime(2026, 1, 1, 10, 0, 0);
        Assert.False(SalonRules.Overlaps(t, t.AddHours(1), t.AddHours(1), t.AddHours(2)));
        Assert.True(SalonRules.Overlaps(t, t.AddHours(1), t.AddMinutes(59), t.AddHours(2)));
    }

    [Fact]
    public void Loyalty_limits_and_commission()
    {
        Assert.Equal(7, SalonRules.LoyaltyPoints(799.99m));
        Assert.Equal(30.51m, SalonRules.Commission(305.08m, 10));
        Assert.True(SubscriptionRules.WithinLimit(null, 1_000_000));
        Assert.False(SubscriptionRules.WithinLimit(3, 3));
    }
}
