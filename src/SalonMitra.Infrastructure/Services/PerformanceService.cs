using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record PerformanceMonth(string Month, decimal Revenue, decimal Services, decimal Commission, decimal Target);
public record PerformanceSummary(IReadOnlyList<PerformanceMonth> Months, double? Rating, int Ratings, IReadOnlyList<(int Rating, string? Comment)> Recent);

public class PerformanceService(AppDbContext db, SalonClock clock)
{
    /// <summary>One person's last months, newest last. Revenue is before tax and net of credit notes.</summary>
    public async Task<PerformanceSummary> ForAsync(int employeeId, int months)
    {
        var first = new DateOnly(clock.Today.Year, clock.Today.Month, 1).AddMonths(1 - months);
        var from = clock.ToUtc(first.ToDateTime(TimeOnly.MinValue));
        var target = await db.Employees.Where(e => e.Id == employeeId).Select(e => e.MonthlyTarget).SingleOrDefaultAsync();
        var lines = await db.InvoiceLines.AsNoTracking().Where(l => l.EmployeeId == employeeId)
            .Join(db.Invoices.Where(i => i.Status == InvoiceStatus.Finalized && i.CreatedDate >= from), l => l.InvoiceId, i => i.Id,
                (l, i) => new { i.CreatedDate, l.Kind, Quantity = l.Quantity - l.CreditedQuantity, Revenue = l.Taxable - l.CreditedTaxable, l.Commission })
            .ToListAsync();
        var rows = Enumerable.Range(0, months).Select(n => first.AddMonths(n)).Select(m =>
        {
            var mine = lines.Where(l => clock.ToLocal(l.CreatedDate) is var d && d.Year == m.Year && d.Month == m.Month).ToList();
            return new PerformanceMonth(m.ToString("MMM yyyy"), mine.Sum(l => l.Revenue), mine.Where(l => l.Kind == ItemKind.Service).Sum(l => l.Quantity), mine.Sum(l => l.Commission), target);
        }).ToList();

        var reviews = db.Reviews.AsNoTracking().Where(r => r.EmployeeId == employeeId);
        var count = await reviews.CountAsync();
        var average = count == 0 ? (double?)null : await reviews.AverageAsync(r => (double)r.Rating);
        var recent = await reviews.OrderByDescending(r => r.Id).Take(5).Select(r => new { r.Rating, r.Comment }).ToListAsync();
        return new(rows, average, count, recent.Select(r => (r.Rating, r.Comment)).ToList());
    }
}
