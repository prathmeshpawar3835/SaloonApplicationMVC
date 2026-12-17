using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record AiRevenue(decimal PreviousSalesAfterCredits, decimal RecentSalesAfterCredits, int PreviousBills, int RecentBills);
public record AiRetention(int PreviousClients, int RecentClients, int ClientsInBothPeriods);
public record AiReorderItem(string Product, string Branch, decimal Stock, decimal ReorderLevel);
public record AiInventory(int BelowReorderLevel, int OutOfStock, int TrackedItems, IReadOnlyList<AiReorderItem> ReorderCandidates);
public record AiUtilization(int BookedMinutes, int ClockedMinutesAfterBreaks, int AttendanceRecords, int CompletedAppointments);
public record AiBusinessSnapshot(DateOnly PeriodStarts, DateOnly RecentStarts, DateOnly PeriodEnds, string Currency,
    AiRevenue? Revenue, AiRetention? Retention, AiInventory? Inventory, AiUtilization? Utilization);

public sealed class AiBusinessMetrics(AppDbContext db, SalonClock clock, SubscriptionService subscriptions)
{
    public async Task<AiBusinessSnapshot> BuildAsync(int? branchId, CancellationToken ct)
    {
        var tenant = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        if (branchId is int selected && (db.CurrentBranchId is int assigned && selected != assigned
            || !await db.Branches.AnyAsync(row => row.Id == selected, ct))) throw new BusinessException("Choose a branch you can access.");
        branchId ??= db.CurrentBranchId;
        var plan = await subscriptions.GetStatusAsync(tenant);
        var endDay = clock.Today;
        var recentDay = endDay.AddDays(-30);
        var firstDay = recentDay.AddDays(-30);
        var end = clock.ToUtc(endDay.ToDateTime(TimeOnly.MinValue));
        var middle = clock.ToUtc(recentDay.ToDateTime(TimeOnly.MinValue));
        var start = clock.ToUtc(firstDay.ToDateTime(TimeOnly.MinValue));

        AiRevenue? revenue = null;
        if (plan.Has(Features.Billing))
        {
            var totals = await db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized
                    && i.CreatedDate >= start && i.CreatedDate < end && (branchId == null || i.BranchId == branchId))
                .GroupBy(i => i.CreatedDate >= middle)
                .Select(group => new { Recent = group.Key, Sales = group.Sum(i => i.Total - i.Credited), Bills = group.Count() })
                .ToDictionaryAsync(row => row.Recent, ct);
            var before = totals.GetValueOrDefault(false);
            var recent = totals.GetValueOrDefault(true);
            revenue = new(before?.Sales ?? 0, recent?.Sales ?? 0, before?.Bills ?? 0, recent?.Bills ?? 0);
        }

        var visits = db.Appointments.AsNoTracking().Where(a => a.Status == AppointmentStatus.Completed
            && a.StartUtc >= start && a.StartUtc < end && (branchId == null || a.BranchId == branchId));
        var recentVisits = visits.Where(a => a.StartUtc >= middle);
        AiRetention? retention = null;
        if (plan.Has(Features.Customers) && plan.Has(Features.Appointments))
        {
            var previous = visits.Where(a => a.StartUtc < middle).Select(a => a.CustomerId).Distinct();
            var recent = recentVisits.Select(a => a.CustomerId).Distinct();
            retention = new(await previous.CountAsync(ct), await recent.CountAsync(ct), await recent.Intersect(previous).CountAsync(ct));
        }

        AiInventory? inventory = null;
        if (plan.Has(Features.Inventory))
        {
            var stock = from row in db.Stocks.AsNoTracking()
                        join product in db.Products.AsNoTracking() on row.ProductId equals product.Id
                        join branch in db.Branches.AsNoTracking() on row.BranchId equals branch.Id
                        where product.IsActive && (branchId == null || row.BranchId == branchId)
                        select new { row.Quantity, product.MinimumStock, Product = product.Name, Branch = branch.Name };
            var candidates = await stock.Where(row => row.Quantity <= 0 || row.Quantity < row.MinimumStock)
                .OrderBy(row => row.Quantity).ThenBy(row => row.Product).ThenBy(row => row.Branch)
                .Select(row => new AiReorderItem(row.Product, row.Branch, row.Quantity, row.MinimumStock)).Take(12).ToListAsync(ct);
            inventory = new(await stock.CountAsync(row => row.Quantity > 0 && row.Quantity < row.MinimumStock, ct),
                await stock.CountAsync(row => row.Quantity <= 0, ct), await stock.CountAsync(ct), candidates);
        }

        AiUtilization? utilization = null;
        if (plan.Has(Features.Staff) && plan.Has(Features.Appointments))
        {
            var attendance = db.Attendances.AsNoTracking().Where(a => a.Date >= recentDay && a.Date < endDay
                && a.CheckOutUtc != null && (branchId == null || a.BranchId == branchId));
            var clocked = await attendance.Select(a => EF.Functions.DateDiffMinute(a.CheckInUtc, a.CheckOutUtc!.Value) - a.BreakMinutes)
                .SumAsync(minutes => (int?)(minutes > 0 ? minutes : 0), ct);
            var booked = await recentVisits.SumAsync(a => (int?)EF.Functions.DateDiffMinute(a.StartUtc, a.EndUtc), ct);
            utilization = new(booked ?? 0, clocked ?? 0, await attendance.CountAsync(ct), await recentVisits.CountAsync(ct));
        }

        return new(firstDay, recentDay, endDay, Prefs.Current.Currency, revenue, retention, inventory, utilization);
    }
}
