using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record ReviewsPage(IReadOnlyList<Review> Reviews, IReadOnlyList<(ReviewRequest Request, string? Customer, string? Link)> Pending, double Average, int Count, int[] Spread, Tenant Salon, bool HasPublicUrl);

/// <summary>Ratings from customers: ask for them, read them, reply, and send happy customers to Google.</summary>
[RequireFeature(Features.Customers)]
public class ReviewsController(AppDbContext db, ReviewService reviews, ITenantContext tenant) : OwnerController
{
    public async Task<IActionResult> Index(int stars = 0)
    {
        var all = db.Reviews.AsNoTracking();
        var count = await all.CountAsync();
        var average = count == 0 ? 0 : await all.AverageAsync(r => (double)r.Rating);
        var spread = new int[6];
        foreach (var g in await all.GroupBy(r => r.Rating).Select(g => new { g.Key, N = g.Count() }).ToListAsync()) if (g.Key is >= 1 and <= 5) spread[g.Key] = g.N;
        var list = await all.Where(r => stars == 0 || r.Rating == stars).Include(r => r.Customer).Include(r => r.Employee).OrderByDescending(r => r.Id).Take(100).ToListAsync();
        var pending = await db.ReviewRequests.AsNoTracking().Where(r => r.Status == ReviewRequestStatus.Pending && r.ExpiresUtc > DateTime.UtcNow).OrderByDescending(r => r.Id).Take(50).ToListAsync();
        var names = await db.Customers.AsNoTracking().Where(c => pending.Select(p => p.CustomerId).Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.FullName);
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenant.TenantId);
        ViewBag.Stars = stars;
        return View(new ReviewsPage(list, pending.Select(p => (p, names.GetValueOrDefault(p.CustomerId), reviews.LinkFor(p))).ToList(), average, count, spread, salon, reviews.LinkFor(new ReviewRequest { Token = Guid.Empty }) is not null));
    }

    [HttpPost]
    public async Task<IActionResult> RequestRecent()
    {
        var made = await reviews.RequestRecentAsync();
        return Done(made == 0 ? "Every recent visit already has a rating request." : $"{made} rating links made for the last week's visits.");
    }

    [HttpPost]
    public async Task<IActionResult> Settings(bool autoReviewRequests, string? googleReviewUrl)
    {
        if (!ReviewService.IsValidGoogleUrl(googleReviewUrl)) throw new BusinessException("The review link must be a full web address starting with https://.");
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenant.TenantId);
        (salon.AutoReviewRequests, salon.GoogleReviewUrl) = (autoReviewRequests, string.IsNullOrWhiteSpace(googleReviewUrl) ? null : googleReviewUrl.Trim());
        db.Audit("Settings changes", "Review requests");
        await db.SaveChangesAsync();
        return Done("Saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? reply)
    {
        await reviews.ReplyAsync(id, reply);
        return Done("Reply saved on your Reviews page.");
    }
}

/// <summary>The rating page a customer opens from the link. The long random link is the key; it works once.</summary>
[Route("review/{token:guid}")]
[AllowAnonymous]
public class ReviewLinkController(AppDbContext db, ReviewService reviews) : Controller
{
    private async Task<(ReviewRequest? Request, string? Salon)> LoadAsync(Guid token)
    {
        var tenantId = await db.ReviewRequests.IgnoreQueryFilters().Where(r => r.Token == token).Select(r => (int?)r.TenantId).SingleOrDefaultAsync();
        if (tenantId is null) return (null, null);
        HttpContext.Items[HttpTenantContext.PortalTenant] = tenantId.Value;
        var salon = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.Name).SingleAsync();
        return (await db.ReviewRequests.AsNoTracking().SingleAsync(r => r.Token == token), salon);
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(Guid token)
    {
        var (request, salon) = await LoadAsync(token);
        if (request is null) return NotFound();
        ViewBag.Salon = salon;
        return View(request);
    }

    [HttpPost(""), EnableRateLimiting("login")]
    public async Task<IActionResult> Submit(Guid token, int rating, string? comment)
    {
        var (request, salon) = await LoadAsync(token);
        if (request is null) return NotFound();
        ViewBag.Salon = salon;
        try { ViewBag.Result = await reviews.SubmitAsync(token, rating, comment); }
        catch (BusinessException ex) { ViewBag.Error = ex.Message; }
        return View("Index", request);
    }
}
