using SalonMitra.Application.BusinessLogic;

namespace SalonMitra.UnitTests;

public class RulesTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    [Theory]
    [InlineData(-10, 5, SubscriptionState.Active)]
    [InlineData(-30, -1, SubscriptionState.Grace)]
    [InlineData(-30, -8, SubscriptionState.Expired)]
    [InlineData(1, 30, SubscriptionState.None)]
    public void Subscription_state_follows_the_dates_and_grace(int start, int end, SubscriptionState expected) =>
        Assert.Equal(expected, SubscriptionRules.State(Today.AddDays(start), Today.AddDays(end), 7, Today));

    [Fact]
    public void Lifetime_terms_stay_active_and_give_no_credit()
    {
        Assert.Equal(SubscriptionState.Active, SubscriptionRules.State(Today.AddYears(-5), null, 0, Today));
        Assert.Equal(0, SubscriptionRules.UnusedCredit(1000, Today.AddDays(-5), null, Today));
    }

    [Fact]
    public void Proration_credits_the_unused_days_including_today() =>
        Assert.Equal(500, SubscriptionRules.UnusedCredit(1000, Today.AddDays(-5), Today.AddDays(4), Today));

    [Theory]
    [InlineData(null, 999, true)]
    [InlineData(3, 2, true)]
    [InlineData(3, 3, false)]
    public void Limits_stop_at_the_number_allowed(int? limit, int current, bool allowed) =>
        Assert.Equal(allowed, SubscriptionRules.WithinLimit(limit, current));

    [Theory]
    [InlineData(99.99, 0)]
    [InlineData(100, 1)]
    [InlineData(1250, 12)]
    [InlineData(-10, 0)]
    public void One_point_for_every_full_hundred(double total, int points) =>
        Assert.Equal(points, SalonRules.LoyaltyPoints((decimal)total));

    [Fact]
    public void A_booking_may_start_the_minute_another_ends()
    {
        var at = new DateTime(2026, 6, 15, 10, 0, 0);
        Assert.False(SalonRules.Overlaps(at, at.AddHours(1), at.AddHours(1), at.AddHours(2)));
        Assert.True(SalonRules.Overlaps(at, at.AddHours(1), at.AddMinutes(59), at.AddHours(2)));
    }
}
