using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Controllers;

public record SalonCard(string Name, string Slug, string? City, double Rating, int Reviews, int Services, decimal? From);
public record DirectoryScreen(IReadOnlyList<SalonCard> Salons, string? Query, string? City, string? Category,
    decimal? MaxPrice, double? MinRating, int Page, int PageCount);

[AllowAnonymous, Route("discover")]
public class DiscoverController(AppDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? city, string? category, decimal? maxPrice,
        double? minRating, int page = 1, CancellationToken ct = default)
    {
        const int pageSize = 18;
        q = q?.Trim();
        city = city?.Trim();
        category = category?.Trim();
        if (!ModelState.IsValid || q?.Length > 100 || city?.Length > 100 || category?.Length > 100
            || maxPrice is < 0 || minRating is < 1 or > 5 || minRating is double rating && !double.IsFinite(rating))
            return BadRequest();

        var salons = db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.ListInDirectory && t.OnlineBookingEnabled);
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
                     select new { branch.TenantId, service.Id, service.Name, service.Category, Price = setting.Price ?? service.Price };

        if (!string.IsNullOrEmpty(city))
            salons = salons.Where(t => t.City == city || branches.Any(b => b.TenantId == t.Id && b.City == city));
        if (!string.IsNullOrEmpty(q))
            salons = salons.Where(t => t.Name.Contains(q) || (t.City != null && t.City.Contains(q))
                || branches.Any(b => b.TenantId == t.Id && (b.Name.Contains(q) || (b.City != null && b.City.Contains(q)) || (b.Area != null && b.Area.Contains(q))))
                || offers.Any(s => s.TenantId == t.Id && s.Name.Contains(q)));
        if (!string.IsNullOrEmpty(category)) offers = offers.Where(s => s.Category == category);
        if (maxPrice is decimal maximum) offers = offers.Where(s => s.Price <= maximum);
        if (!string.IsNullOrEmpty(category) || maxPrice.HasValue)
            salons = salons.Where(t => offers.Any(s => s.TenantId == t.Id));
        if (minRating is double minimum)
            salons = salons.Where(t => reviews.Where(r => r.TenantId == t.Id).Average(r => (double?)r.Rating) >= minimum);

        var total = await salons.CountAsync(ct);
        var pageCount = Math.Max(1, (total + pageSize - 1) / pageSize);
        page = Math.Clamp(page, 1, pageCount);
        var found = await salons.OrderBy(t => t.Name).ThenBy(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new SalonCard(t.Name, t.Slug, t.City,
                reviews.Where(r => r.TenantId == t.Id).Average(r => (double?)r.Rating) ?? 0,
                reviews.Count(r => r.TenantId == t.Id),
                offers.Where(s => s.TenantId == t.Id).Select(s => s.Id).Distinct().Count(),
                offers.Where(s => s.TenantId == t.Id).Min(s => (decimal?)s.Price))).ToListAsync(ct);
        return View(new DirectoryScreen(found, q, city, category, maxPrice, minRating, page, pageCount));
    }
}
