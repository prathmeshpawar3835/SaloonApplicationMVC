using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Controllers;

public record SalonCard(int BranchId, string Branch, string Name, string Slug, string? City, string? Area,
    TimeOnly Opens, TimeOnly Closes, double? Lat, double? Lng, double? Rating, int Reviews,
    int Services, decimal? From, string Currency, int? GalleryFile);
public record DirectoryScreen(List<SalonCard> Cards, List<string> Cities, string? Q, string? City,
    string? Area, string? Service, decimal? MaxPrice, int? Rating, int Page, bool More);

/// <summary>Read-only public projection. Every branch and service joins back to an eligible, opted-in tenant.</summary>
[AllowAnonymous, Route("discover")]
public class DiscoverController(AppDbContext db, SalonClock clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? city, string? area, string? service,
        decimal? maxPrice, int? rating, CancellationToken ct, int page = 1)
    {
        const int pageSize = 12;
        if (!ModelState.IsValid || page is < 1 or > 10000 || maxPrice is < 0 or > 999999999 ||
            rating is < 1 or > 5 || new[] { q, city, area, service }.Any(s => s?.Length > 100)) return BadRequest();
        (q, city, area, service) = (q?.Trim(), city?.Trim(), area?.Trim(), service?.Trim());

        // The same latest-started plan and inclusive grace period as SubscriptionService.
        // Partition the supported time zones by local day. No request-time staff preference can change eligibility.
        var utc = clock.UtcNow;
        var today = DateOnly.FromDateTime(utc);
        var prior = today.AddDays(-1);
        var next = today.AddDays(1);
        var days = Prefs.TimeZones.ToDictionary(zone => zone,
            zone => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById(zone))));
        var behind = days.Where(p => p.Value == prior).Select(p => p.Key).ToArray();
        var ahead = days.Where(p => p.Value == next).Select(p => p.Key).ToArray();
        var eligible = from t in db.Tenants.AsNoTracking()
            where t.Status == TenantStatus.Active && t.ListInDirectory && t.OnlineBookingEnabled
            let local = behind.Contains(t.TimeZoneId) ? prior : ahead.Contains(t.TimeZoneId) ? next : today
            from plan in db.Subscriptions.AsNoTracking().Where(s => s.TenantId == t.Id && s.StartsOn <= local)
                .OrderByDescending(s => s.StartsOn).ThenByDescending(s => s.Id).Take(1)
            where (plan.EndsOn == null || plan.EndsOn.Value.AddDays(plan.GraceDays) >= local)
                && ("," + plan.Features + ",").Contains("," + Features.OnlineBooking + ",")
                && ("," + plan.Features + ",").Contains("," + Features.Appointments + ",")
            select t;
        var branches = from salon in eligible
            join b in db.Branches.IgnoreQueryFilters().AsNoTracking() on salon.Id equals b.TenantId
            where b.IsActive
            select new { Salon = salon, Branch = b };
        var cities = await branches.Select(x => x.Branch.City ?? x.Salon.City).Where(c => c != null && c != "")
            .Distinct().OrderBy(c => c).Select(c => c!).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(q)) branches = branches.Where(x => x.Salon.Name.Contains(q) || x.Branch.Name.Contains(q));
        if (!string.IsNullOrWhiteSpace(city)) branches = branches.Where(x => x.Salon.City == city || x.Branch.City == city);
        if (!string.IsNullOrWhiteSpace(area)) branches = branches.Where(x => x.Branch.Area != null && x.Branch.Area.Contains(area));

        // A missing override means the salon's regular service and price, exactly as on Book/Index.
        var services = db.Services.IgnoreQueryFilters().AsNoTracking().Where(s => s.IsActive && !s.IsDeleted);
        if (!string.IsNullOrWhiteSpace(service))
            services = services.Where(s => s.Name.Contains(service) || s.Category.Contains(service));
        var localPrices = db.ServiceBranches.AsNoTracking().IgnoreQueryFilters();
        var reviews = db.Reviews.AsNoTracking().IgnoreQueryFilters();
        var gallery = db.Files.AsNoTracking().IgnoreQueryFilters().Where(f => f.Kind == FileKinds.Gallery && f.IsPublic);
        var priceSummary = from branch in db.Branches.IgnoreQueryFilters()
            join serviceItem in services on branch.TenantId equals serviceItem.TenantId
            join price in localPrices on new { branch.TenantId, ServiceId = serviceItem.Id, BranchId = branch.Id }
                equals new { price.TenantId, price.ServiceId, price.BranchId } into prices
            from price in prices.DefaultIfEmpty()
            where branch.IsActive && (price == null || price.Available)
            group price.Price ?? serviceItem.Price by branch.Id into offers
            select new { BranchId = offers.Key, Min = (decimal?)offers.Min(), Count = (int?)offers.Count() };
        var reviewSummary = from review in reviews
            group review by review.TenantId into feedback
            select new { TenantId = feedback.Key, Rating = feedback.Average(r => (double?)r.Rating), Count = (int?)feedback.Count() };
        var matches = from x in branches
            join price in priceSummary on x.Branch.Id equals price.BranchId into prices
            from price in prices.DefaultIfEmpty()
            join review in reviewSummary on x.Salon.Id equals review.TenantId into feedback
            from review in feedback.DefaultIfEmpty()
            select new { x.Salon, x.Branch, From = price.Min, Count = price.Count ?? 0,
                review.Rating, Reviews = review.Count ?? 0 };
        if (!string.IsNullOrWhiteSpace(service)) matches = matches.Where(x => x.Count > 0);
        if (maxPrice is not null) matches = matches.Where(x => x.Salon.Currency == "INR" && x.From <= maxPrice);
        if (rating is not null) matches = matches.Where(x => x.Rating >= rating);
        var cards = await matches.OrderBy(x => x.Salon.Name).ThenBy(x => x.Branch.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1)
            .Select(x => new SalonCard(x.Branch.Id, x.Branch.Name, x.Salon.Name, x.Salon.Slug,
                x.Branch.City ?? x.Salon.City, x.Branch.Area, x.Branch.OpensAt, x.Branch.ClosesAt,
                x.Branch.Latitude, x.Branch.Longitude, x.Rating, x.Reviews, x.Count, x.From, x.Salon.Currency,
                gallery.Where(f => f.TenantId == x.Salon.Id).OrderByDescending(f => f.Id).Select(f => (int?)f.Id).FirstOrDefault()))
            .ToListAsync(ct);
        return View(new DirectoryScreen(cards.Take(pageSize).ToList(), cities, q, city, area, service,
            maxPrice, rating, page, cards.Count > pageSize));
    }
}
