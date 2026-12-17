using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Controllers;

public record SalonCard(string Name, string Slug, string? City, string Currency, double Rating, int Reviews, int Services, decimal? From,
    double? DistanceKm = null);
public record DirectoryLocation(double Latitude, double Longitude, double Radius);
public record DirectoryScreen(IReadOnlyList<SalonCard> Salons, string? Query, string? City, string? Category,
    decimal? MaxPrice, double? MinRating, int Page, int PageCount, DirectoryLocation? Location = null);

[AllowAnonymous, Route("discover")]
public class DiscoverController(AppDbContext db) : Controller
{
    [HttpGet("")]
    public Task<IActionResult> Index(string? q, string? city, string? category, decimal? maxPrice,
        double? minRating, int page = 1, CancellationToken ct = default) =>
        DirectoryAsync(q, city, category, maxPrice, minRating, page, null, ct);

    [HttpGet("compare")]
    public async Task<IActionResult> Compare([FromQuery] string[]? salon, CancellationToken ct)
    {
        var selected = (salon ?? []).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (selected.Length is < 2 or > 3 || selected.Any(slug => string.IsNullOrWhiteSpace(slug) || slug.Length > 100))
        {
            TempData["Error"] = "Select two or three salons to compare.";
            return RedirectToAction(nameof(Index));
        }
        return await DirectoryAsync(null, null, null, null, null, 1, null, ct, selected);
    }

    [HttpPost("nearby"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Nearby(string? q, string? city, string? category, decimal? maxPrice, double? minRating,
        double? latitude, double? longitude, double radius = 15, int page = 1, CancellationToken ct = default)
    {
        if (latitude is not double lat || longitude is not double lng || !double.IsFinite(lat) || lat is < -90 or > 90
            || !double.IsFinite(lng) || lng is < -180 or > 180 || !double.IsFinite(radius) || radius is < 1 or > 100)
            return Task.FromResult<IActionResult>(BadRequest());
        return DirectoryAsync(q, city, category, maxPrice, minRating, page, new DirectoryLocation(lat, lng, radius), ct);
    }

    private async Task<IActionResult> DirectoryAsync(string? q, string? city, string? category, decimal? maxPrice,
        double? minRating, int page, DirectoryLocation? location, CancellationToken ct, string[]? comparison = null)
    {
        const int pageSize = 18;
        q = q?.Trim();
        city = city?.Trim();
        category = category?.Trim();
        if (!ModelState.IsValid || q?.Length > 100 || city?.Length > 100 || category?.Length > 100
            || maxPrice is < 0 || minRating is < 1 or > 5 || minRating is double rating && !double.IsFinite(rating))
            return BadRequest();

        var salons = db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.ListInDirectory && t.OnlineBookingEnabled);
        if (comparison is not null) salons = salons.Where(t => comparison.Contains(t.Slug));
        var branches = db.Branches.IgnoreQueryFilters().AsNoTracking().Where(b => b.IsActive);
        var catalog = db.Services.IgnoreQueryFilters().AsNoTracking().Where(s => s.IsActive && !s.IsDeleted);
        var overrides = db.ServiceBranches.IgnoreQueryFilters().AsNoTracking();
        var visits = db.Appointments.IgnoreQueryFilters().AsNoTracking().Where(a => a.Status == AppointmentStatus.Completed);
        var reviews = from review in db.Reviews.IgnoreQueryFilters().AsNoTracking()
                      join visit in visits on new { review.TenantId, review.BranchId, review.AppointmentId, review.CustomerId }
                          equals new { visit.TenantId, visit.BranchId, AppointmentId = visit.Id, visit.CustomerId }
                      select review;

        var offers = from branch in branches
                     join service in catalog on branch.TenantId equals service.TenantId
                     join setting in overrides on new { branch.TenantId, BranchId = branch.Id, ServiceId = service.Id }
                         equals new { setting.TenantId, setting.BranchId, setting.ServiceId } into settings
                     from setting in settings.DefaultIfEmpty()
                     where setting == null || setting.Available
                     select new { branch.TenantId, BranchId = branch.Id, service.Id, service.Name, service.Category, Price = setting.Price ?? service.Price };

        if (!string.IsNullOrEmpty(city))
            salons = salons.Where(t => t.City == city || branches.Any(b => b.TenantId == t.Id && b.City == city));
        if (!string.IsNullOrEmpty(q))
            salons = salons.Where(t => t.Name.Contains(q) || (t.City != null && t.City.Contains(q))
                || branches.Any(b => b.TenantId == t.Id && (b.Name.Contains(q) || (b.City != null && b.City.Contains(q)) || (b.Area != null && b.Area.Contains(q))))
                || offers.Any(s => s.TenantId == t.Id && s.Name.Contains(q)));
        if (!string.IsNullOrEmpty(category)) offers = offers.Where(s => s.Category == category);
        if (maxPrice is decimal maximum) offers = offers.Where(s => s.Price <= maximum);
        if (minRating is double minimum)
            salons = salons.Where(t => reviews.Where(r => r.TenantId == t.Id).Average(r => (double?)r.Rating) >= minimum);

        const double radians = Math.PI / 180;
        const double earthRadiusKm = 6371;
        var distances = branches.Where(b => false).Select(b => new { b.TenantId, BranchId = b.Id, Chord = 0.0 });
        if (location is not null)
        {
            var latitude = location.Latitude * radians;
            var longitude = location.Longitude * radians;
            var cosine = Math.Cos(latitude);
            var maxChord = Math.Pow(Math.Sin(location.Radius / (2 * earthRadiusKm)), 2);
            distances = branches.Where(b => b.Latitude >= -90 && b.Latitude <= 90 && b.Longitude >= -180 && b.Longitude <= 180)
                .Select(b => new
                {
                    b.TenantId,
                    BranchId = b.Id,
                    Chord = Math.Pow(Math.Sin((b.Latitude!.Value * radians - latitude) / 2), 2)
                        + cosine * Math.Cos(b.Latitude.Value * radians) * Math.Pow(Math.Sin((b.Longitude!.Value * radians - longitude) / 2), 2)
                });
            salons = salons.Where(t => distances.Any(d => d.TenantId == t.Id && d.Chord <= maxChord));
            offers = offers.Where(o => distances.Any(d => d.BranchId == o.BranchId && d.TenantId == o.TenantId && d.Chord <= maxChord));
        }
        if (!string.IsNullOrEmpty(category) || maxPrice.HasValue)
            salons = salons.Where(t => offers.Any(s => s.TenantId == t.Id));

        var total = comparison?.Length ?? await salons.CountAsync(ct);
        var pageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pageCount);
        var ranked = salons.Select(t => new { Tenant = t, Chord = distances.Where(d => d.TenantId == t.Id).Min(d => (double?)d.Chord) });
        var found = await ranked.OrderBy(row => row.Chord).ThenBy(row => row.Tenant.Name).ThenBy(row => row.Tenant.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(row => new
            {
                row.Tenant.Name, row.Tenant.Slug, row.Tenant.City, row.Tenant.Currency, row.Chord,
                Rating = reviews.Where(r => r.TenantId == row.Tenant.Id).Average(r => (double?)r.Rating) ?? 0,
                Reviews = reviews.Count(r => r.TenantId == row.Tenant.Id),
                Services = offers.Where(s => s.TenantId == row.Tenant.Id).Select(s => s.Id).Distinct().Count(),
                From = offers.Where(s => s.TenantId == row.Tenant.Id).Min(s => (decimal?)s.Price)
            }).ToListAsync(ct);
        var cards = found.Select(s => new SalonCard(s.Name, s.Slug, s.City, s.Currency, s.Rating, s.Reviews, s.Services, s.From,
            s.Chord is double chord ? 2 * earthRadiusKm * Math.Asin(Math.Sqrt(Math.Clamp(chord, 0, 1))) : null)).ToList();
        if (comparison is not null)
        {
            if (cards.Count == comparison.Length) return View(nameof(Compare), cards);
            TempData["Error"] = "Some selected salons are no longer listed.";
            return RedirectToAction(nameof(Index));
        }
        return View("Index", new DirectoryScreen(cards, q, city, category, maxPrice, minRating, page, pageCount, location));
    }
}
