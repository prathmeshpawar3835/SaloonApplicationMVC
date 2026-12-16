using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public record Insight(string Area, string Headline, string Detail, string Action, string? Url);

/// <summary>
/// Suggestions worked out from the salon's own numbers by fixed rules. This is plain arithmetic on bookings, bills and ratings,
/// not a machine-learning model, and every suggestion shows the figures it came from.
/// </summary>
public class InsightService(AppDbContext db, SalonClock clock)
{
    public async Task<IReadOnlyList<Insight>> BuildAsync()
    {
        var list = new List<Insight>();
        var now = clock.UtcNow;
        var d30 = now.AddDays(-30); var d60 = now.AddDays(-60); var d90 = now.AddDays(-90);

        // 1. Quiet and busy hours, from the last 60 days of bookings.
        var starts = await db.Appointments.AsNoTracking().Where(a => a.StartUtc >= d60 && a.StartUtc < now && a.Status != AppointmentStatus.Cancelled).Select(a => a.StartUtc).ToListAsync();
        if (starts.Count >= 40)
        {
            var byHour = starts.GroupBy(s => clock.ToLocal(s).Hour).ToDictionary(g => g.Key, g => g.Count());
            var open = byHour.Keys.Order().ToList();
            var peak = byHour.MaxBy(h => h.Value);
            var quiet = byHour.Where(h => h.Value <= peak.Value / 3 && h.Key != peak.Key).OrderBy(h => h.Value).FirstOrDefault();
            if (quiet.Value > 0 || byHour.Any(h => h.Value <= peak.Value / 3))
                list.Add(new("Bookings", $"{Hour(quiet.Key)} is your quietest hour", $"{quiet.Value} bookings at {Hour(quiet.Key)} in 60 days, against {peak.Value} at {Hour(peak.Key)}.",
                    "Try an off-peak offer for that hour to fill empty chairs.", "/Owner/Offers"));
        }

        // 2. A service whose bookings dropped by a third or more compared with the 30 days before.
        var items = await db.AppointmentItems.AsNoTracking().Where(i => db.Appointments.Any(a => a.Id == i.AppointmentId && a.Status == AppointmentStatus.Completed && a.StartUtc >= d60 && a.StartUtc < now))
            .Select(i => new { i.ServiceId, Name = i.Service!.Name, Recent = db.Appointments.Any(a => a.Id == i.AppointmentId && a.StartUtc >= d30) }).ToListAsync();
        foreach (var g in items.GroupBy(i => (i.ServiceId, i.Name)))
        {
            var recent = g.Count(i => i.Recent); var before = g.Count() - recent;
            if (before >= 10 && recent <= before * 2 / 3)
                list.Add(new("Services", $"{g.Key.Name} is down {100 - recent * 100 / before}%", $"{recent} bookings in the last 30 days against {before} in the 30 days before.", "Check the price, the staff who do it, or run a reminder campaign.", "/Owner/Marketing"));
        }

        // 3. Regular customers who have gone quiet: three or more visits, nothing in 90 days.
        var lapsed = await db.Appointments.AsNoTracking().Where(a => a.Status == AppointmentStatus.Completed).GroupBy(a => a.CustomerId)
            .Select(g => new { g.Key, Visits = g.Count(), Last = g.Max(a => a.StartUtc) }).Where(x => x.Visits >= 3 && x.Last < d90).CountAsync();
        if (lapsed > 0)
            list.Add(new("Customers", $"{lapsed} regular customers have not been back in 90 days", "They came at least three times before.", "Message them from the Due to come back list.", "/Rebook"));

        // 4. No-show rate.
        var booked = await db.Appointments.AsNoTracking().CountAsync(a => a.StartUtc >= d60 && a.StartUtc < now && (a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.NoShow));
        var noShows = await db.Appointments.AsNoTracking().CountAsync(a => a.StartUtc >= d60 && a.StartUtc < now && a.Status == AppointmentStatus.NoShow);
        if (booked >= 20 && noShows * 100 / booked >= 8)
            list.Add(new("Bookings", $"{noShows * 100 / booked}% of bookings were no-shows", $"{noShows} of {booked} bookings in 60 days.", "Ask for a deposit or set a no-show fee.", "/NoShowFees"));

        // 5. Ratings falling: the last 30 days against the 30 before.
        var recentAvg = await db.Reviews.AsNoTracking().Where(r => r.CreatedDate >= d30).Select(r => (double?)r.Rating).AverageAsync();
        var beforeAvg = await db.Reviews.AsNoTracking().Where(r => r.CreatedDate >= d60 && r.CreatedDate < d30).Select(r => (double?)r.Rating).AverageAsync();
        if (recentAvg is double ra && beforeAvg is double ba && ba - ra >= 0.4)
            list.Add(new("Quality", $"Average rating fell from {ba:0.0} to {ra:0.0}", "Comparing the last 30 days with the 30 before.", "Read the low ratings and reply to them.", "/Owner/Reviews"));

        // 6. Unreplied low ratings.
        var open2 = await db.Reviews.AsNoTracking().CountAsync(r => r.Rating <= 2 && r.OwnerReply == null && r.CreatedDate >= d30);
        if (open2 > 0)
            list.Add(new("Quality", $"{open2} low rating{(open2 == 1 ? "" : "s")} without a reply", "Ratings of 1 or 2 in the last 30 days.", "Reply and, if you can, win the customer back.", "/Owner/Reviews"));
        return list;

        static string Hour(int h) => DateTime.Today.AddHours(h).ToString("h tt");
    }
}
