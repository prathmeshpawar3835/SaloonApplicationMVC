namespace SalonMitra.Application.BusinessLogic;

public enum SubscriptionState { None, Active, Grace, Expired }

public static class Features
{
    public const string Appointments = "Appointments";
    public const string Billing = "Billing";
    public const string Inventory = "Inventory";
    public const string Staff = "Staff";
    public const string Customers = "Customers";
    public const string Branding = "Branding";
    public const string OnlineBooking = "OnlineBooking";
    public const string Memberships = "Memberships";
    public const string Marketing = "Marketing";
    public const string Payroll = "Payroll";
    public const string Reports = "Reports";
    public const string Ai = "Ai";
    public static readonly string[] All = [Appointments, Billing, Inventory, Staff, Customers, Branding, OnlineBooking, Memberships, Marketing, Payroll, Reports, Ai];
}

public static class SubscriptionRules
{
    public static SubscriptionState State(DateOnly? startsOn, DateOnly? endsOn, int graceDays, DateOnly today)
    {
        if (startsOn is null || today < startsOn) return SubscriptionState.None;
        if (endsOn is null || today <= endsOn) return SubscriptionState.Active;
        return today <= endsOn.Value.AddDays(graceDays) ? SubscriptionState.Grace : SubscriptionState.Expired;
    }

    public static bool AllowsChanges(SubscriptionState state) => state is SubscriptionState.Active or SubscriptionState.Grace;

    public static bool HasFeature(string featureList, string feature) =>
        featureList.Split(',', StringSplitOptions.RemoveEmptyEntries).Contains(feature);

    public static bool WithinLimit(int? limit, int currentCount) => limit is null || currentCount < limit;

    /// <summary>
    /// Proration rule: an upgrade credits the unused days of what was paid, today included in the new plan.
    /// Lifetime and free terms give no credit.
    /// </summary>
    public static decimal UnusedCredit(decimal paid, DateOnly startsOn, DateOnly? endsOn, DateOnly today)
    {
        if (paid <= 0 || endsOn is not DateOnly end || today > end) return 0;
        var total = end.DayNumber - startsOn.DayNumber + 1;
        var left = end.DayNumber - (today < startsOn ? startsOn : today).DayNumber + 1;
        return BillingCalculator.Round(paid * left / total);
    }
}

public static class SalonRules
{
    /// <summary>Intervals are half open: a booking may start the minute another ends.</summary>
    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) => aStart < bEnd && bStart < aEnd;

    /// <summary>One loyalty point for every full 100 rupees billed.</summary>
    public static int LoyaltyPoints(decimal total) => total <= 0 ? 0 : (int)(total / 100m);

    public static decimal Commission(decimal taxable, decimal percent) => BillingCalculator.Round(taxable * percent / 100m);
}
