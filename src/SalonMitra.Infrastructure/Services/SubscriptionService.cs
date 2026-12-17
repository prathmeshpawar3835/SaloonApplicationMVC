using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record SubscriptionQuote(SubscriptionPlan Plan, SubscriptionChange Kind, DateOnly StartsOn, DateOnly? EndsOn,
    decimal Price, decimal Credit, decimal Discount, decimal Tax, decimal Total, string? CouponCode);

public record SubscriptionStatusInfo(TenantSubscription? Current, SubscriptionState State)
{
    public bool AllowsChanges => SubscriptionRules.AllowsChanges(State);
    public bool Has(string feature) => Current is not null && SubscriptionRules.HasFeature(Current.Features, feature);
}

public class SubscriptionService(AppDbContext db, SalonClock clock)
{
    public async Task<SubscriptionStatusInfo> GetStatusAsync(int tenantId)
    {
        var today = clock.Today;
        // The newest row that has started wins; a queued renewal takes over on its start date.
        var current = await db.Subscriptions.AsNoTracking().Include(s => s.Plan)
            .Where(s => s.TenantId == tenantId && s.StartsOn <= today)
            .OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id)
            .FirstOrDefaultAsync();
        var state = SubscriptionRules.State(current?.StartsOn, current?.EndsOn, current?.GraceDays ?? 0, today);
        return new(current, state);
    }

    /// <summary>Works out what a plan would cost this salon today and when it would start.</summary>
    public async Task<SubscriptionQuote> QuoteAsync(int tenantId, int planId, string? couponCode = null, bool requireActive = true)
    {
        var plan = await db.Plans.AsNoTracking().SingleOrDefaultAsync(p => p.Id == planId && (p.IsActive || !requireActive))
            ?? throw new BusinessException("Choose an active plan.");
        var today = clock.Today;
        var latest = await db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.TenantId == tenantId)
            .OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id).FirstOrDefaultAsync();
        var running = latest is not null && (latest.EndsOn is null || latest.EndsOn >= today);

        var kind = latest is null || latest.IsTrial ? SubscriptionChange.New
            : latest.PlanId == planId ? SubscriptionChange.Renewal
            : plan.Price >= latest.Plan!.Price ? SubscriptionChange.Upgrade : SubscriptionChange.Downgrade;
        if (kind == SubscriptionChange.Renewal && latest!.EndsOn is null) throw new BusinessException("This salon already has a lifetime subscription.");
        // Renewals and downgrades wait for the current term to finish; new and upgraded plans start at once.
        var queued = running && kind is SubscriptionChange.Renewal or SubscriptionChange.Downgrade && latest!.EndsOn is not null;
        var start = queued ? latest!.EndsOn!.Value.AddDays(1) : today;
        var credit = running && kind == SubscriptionChange.Upgrade
            ? Math.Min(plan.Price, SubscriptionRules.UnusedCredit(latest!.Amount, latest.StartsOn, latest.EndsOn, today)) : 0;

        var discount = 0m;
        string? code = null;
        if (!string.IsNullOrWhiteSpace(couponCode))
        {
            code = couponCode.Trim().ToUpperInvariant();
            var coupon = await db.SubscriptionCoupons.AsNoTracking().SingleOrDefaultAsync(c => c.Code == code && c.IsActive && c.ValidFrom <= today && c.ValidTo >= today);
            if (coupon is null || coupon.Used >= coupon.MaxUses) throw new BusinessException("That coupon is not valid.");
            discount = Math.Min(plan.Price - credit, BillingCalculator.Round((plan.Price - credit) * coupon.Percent / 100m) + coupon.Amount);
        }
        var net = plan.Price - credit - discount;
        var tax = BillingCalculator.Round(net * plan.TaxPercent / 100m);
        return new(plan, kind, start, plan.ValidityDays is int d ? start.AddDays(d - 1) : null, plan.Price, credit, discount, tax, net + tax, code);
    }

    /// <summary>What the salon uses today that a smaller plan would not allow. Empty means it fits.</summary>
    public async Task<List<string>> FitProblemsAsync(int tenantId, SubscriptionPlan plan)
    {
        var problems = new List<string>();
        async Task Check(string noun, int? limit, Func<Task<int>> used)
        {
            if (limit is not int max) return;
            var now = await used();
            if (now > max) problems.Add($"{noun}: you have {now}, the {plan.Name} plan allows {max}.");
        }
        await Check("Branches", plan.MaxBranches, () => db.Branches.IgnoreQueryFilters().CountAsync(b => b.TenantId == tenantId && b.IsActive));
        await Check("Staff", plan.MaxStaff, () => db.Employees.IgnoreQueryFilters().CountAsync(e => e.TenantId == tenantId && e.IsActive));
        await Check("Customers", plan.MaxCustomers, () => db.Customers.IgnoreQueryFilters().CountAsync(c => c.TenantId == tenantId && !c.IsDeleted));
        return problems;
    }

    public async Task<TenantSubscription> AssignAsync(int tenantId, int planId, bool trial, decimal? amount = null, decimal? tax = null)
    {
        var quote = await QuoteAsync(tenantId, planId);
        var plan = quote.Plan;
        if (trial && plan.TrialDays <= 0) throw new BusinessException("This plan has no free trial.");
        if (trial && await db.Subscriptions.AnyAsync(s => s.TenantId == tenantId))
            throw new BusinessException("A trial is only for new salons.");

        var start = trial ? clock.Today : quote.StartsOn;
        var days = trial ? plan.TrialDays : plan.ValidityDays;
        var charged = trial ? 0 : amount ?? plan.Price - quote.Credit;
        var subscription = new TenantSubscription
        {
            TenantId = tenantId, PlanId = plan.Id, StartsOn = start, EndsOn = days is int d ? start.AddDays(d - 1) : null,
            GraceDays = plan.GraceDays, Amount = charged, TaxAmount = trial ? 0 : tax ?? BillingCalculator.Round(charged * plan.TaxPercent / 100m),
            IsTrial = trial, MaxBranches = plan.MaxBranches, MaxStaff = plan.MaxStaff, MaxCustomers = plan.MaxCustomers,
            MaxAppointments = plan.MaxAppointments, MaxStorageMb = plan.MaxStorageMb,
            Features = plan.Features
        };
        db.Subscriptions.Add(subscription);
        db.Audit("Subscription assigned", $"{plan.Code} {(trial ? "trial " : "")}from {start:yyyy-MM-dd}", tenantId);
        await db.SaveChangesAsync();
        return subscription;
    }

    /// <summary>Stops renewal reminders and records the wish; access continues to the end date.</summary>
    public async Task CancelAsync(int tenantId)
    {
        var today = clock.Today;
        var current = await db.Subscriptions.Where(s => s.TenantId == tenantId && s.StartsOn <= today)
            .OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id).FirstOrDefaultAsync()
            ?? throw new BusinessException("There is no subscription to cancel.");
        current.CancelledOn = current.CancelledOn is null ? today : null;
        db.Audit(current.CancelledOn is null ? "Subscription resumed" : "Subscription cancelled", null, tenantId);
        await db.SaveChangesAsync();
    }

    public async Task EnsureWithinLimitAsync(int tenantId, Func<TenantSubscription, int?> limit, int currentCount, string noun)
    {
        var status = await GetStatusAsync(tenantId);
        if (status.Current is null || !status.AllowsChanges) throw new BusinessException("The subscription is not active.");
        if (!SubscriptionRules.WithinLimit(limit(status.Current), currentCount))
            throw new BusinessException($"Your plan allows {limit(status.Current)} {noun}. Upgrade the plan to add more.");
    }
}
