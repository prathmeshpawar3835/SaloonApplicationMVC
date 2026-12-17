using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record CrmSegment(string Code, string Label, string Rule);

/// <summary>
/// Customer groups worked out from finalized bills, with fixed documented rules (no scoring model). Counts here are of all customers;
/// whoever sends a campaign still narrows the list to people who opted in and to the channel they allow.
/// </summary>
public class CrmService(AppDbContext db, SalonClock clock)
{
    public const decimal VipSpend = 10000m;
    public const int VipVisits = 5;

    public static readonly CrmSegment[] Segments =
    [
        new("vip", "Best customers", $"{VipVisits} or more bills, or ₹{VipSpend:N0} or more spent, in the last 12 months"),
        new("new", "New customers", "First ever bill in the last 30 days"),
        new("onevisit", "Came only once", "Exactly one bill, more than 30 days ago"),
        new("lapsed60", "Slipping away", "Last bill 60 to 90 days ago"),
        new("lapsed90", "Lapsed", "Last bill more than 90 days ago")
    ];

    private record Summary(int CustomerId, int Bills, decimal Spent, DateTime First, DateTime Last, int BillsYear, decimal SpentYear);

    private async Task<List<Summary>> SummariesAsync()
    {
        var year = clock.UtcNow.AddMonths(-12);
        var rows = await db.Invoices.AsNoTracking().Where(i => i.Status == InvoiceStatus.Finalized && i.CustomerId != null)
            .GroupBy(i => i.CustomerId!.Value)
            .Select(g => new
            {
                Id = g.Key, Bills = g.Count(), Spent = g.Sum(i => i.Total - i.Credited), First = g.Min(i => i.CreatedDate), Last = g.Max(i => i.CreatedDate),
                BillsYear = g.Count(i => i.CreatedDate >= year), SpentYear = g.Where(i => i.CreatedDate >= year).Sum(i => i.Total - i.Credited)
            }).ToListAsync();
        return rows.Select(r => new Summary(r.Id, r.Bills, r.Spent, r.First, r.Last, r.BillsYear, r.SpentYear)).ToList();
    }

    private bool Matches(string code, Summary s)
    {
        var now = clock.UtcNow;
        var last = (now - s.Last).TotalDays;
        return code switch
        {
            "vip" => s.BillsYear >= VipVisits || s.SpentYear >= VipSpend,
            "new" => (now - s.First).TotalDays <= 30,
            "onevisit" => s.Bills == 1 && (now - s.First).TotalDays > 30,
            "lapsed60" => last >= 60 && last <= 90,
            "lapsed90" => last > 90,
            _ => false
        };
    }

    public async Task<HashSet<int>> IdsAsync(string code) =>
        Segments.Any(s => s.Code == code) ? (await SummariesAsync()).Where(s => Matches(code, s)).Select(s => s.CustomerId).ToHashSet() : [];

    public async Task<Dictionary<string, int>> CountsAsync()
    {
        var all = await SummariesAsync();
        return Segments.ToDictionary(seg => seg.Code, seg => all.Count(s => Matches(seg.Code, s)));
    }
}
