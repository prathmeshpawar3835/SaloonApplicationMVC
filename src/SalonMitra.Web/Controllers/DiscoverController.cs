using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Controllers;

public record SalonCard(string Name, string Slug, string? City, double Rating, int Reviews, int Services, decimal? From);

/// <summary>Public directory of salons that opted in. Shows only name, city, rating and a link to their own booking page.</summary>
[AllowAnonymous, Route("discover")]
public class DiscoverController(AppDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? city)
    {
        var salons = db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.ListInDirectory && t.OnlineBookingEnabled);
        if (!string.IsNullOrWhiteSpace(q)) salons = salons.Where(t => t.Name.Contains(q.Trim()));
        if (!string.IsNullOrWhiteSpace(city)) salons = salons.Where(t => t.City == city.Trim());
        var found = await salons.OrderBy(t => t.Name).Take(60).Select(t => new { t.Id, t.Name, t.Slug, t.City }).ToListAsync();
        var ids = found.Select(f => f.Id).ToList();
        var ratings = await db.Reviews.IgnoreQueryFilters().AsNoTracking().Where(r => ids.Contains(r.TenantId)).GroupBy(r => r.TenantId).Select(g => new { g.Key, Avg = g.Average(r => (double)r.Rating), N = g.Count() }).ToDictionaryAsync(x => x.Key);
        var services = await db.Services.IgnoreQueryFilters().AsNoTracking().Where(s => ids.Contains(s.TenantId) && s.IsActive && !s.IsDeleted).GroupBy(s => s.TenantId).Select(g => new { g.Key, N = g.Count(), Min = g.Min(s => s.Price) }).ToDictionaryAsync(x => x.Key);
        ViewBag.Cities = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.ListInDirectory && t.City != null).Select(t => t.City!).Distinct().OrderBy(c => c).ToListAsync();
        ViewBag.Q = q; ViewBag.City = city;
        return View(found.Select(f => new SalonCard(f.Name, f.Slug, f.City, ratings.TryGetValue(f.Id, out var r) ? Math.Round(r.Avg, 1) : 0, r?.N ?? 0, services.TryGetValue(f.Id, out var s) ? s.N : 0, s?.Min)).ToList());
    }
}
