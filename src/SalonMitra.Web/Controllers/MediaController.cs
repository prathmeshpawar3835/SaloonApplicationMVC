using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

/// <summary>Serves display versions of shop pictures: right ratio, right size, WebP when the browser accepts it, and the original never exposed.</summary>
public class MediaController(AppDbContext db, ImageService images, SubscriptionService subscriptions) : Controller
{
    [HttpGet("media/{id:int}")]
    public async Task<IActionResult> Get(int id, int w = 640)
    {
        var image = await db.ItemImages.AsNoTracking().IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == id);
        if (image is null || !await MayShowAsync(image)) return NotFound();
        var webp = Request.Headers.Accept.ToString().Contains("image/webp");
        var width = ImageService.SnapWidth(Math.Clamp(w, 80, 1600));
        var etag = $"\"{image.Id}-{image.FocalX}-{image.FocalY}-{image.Zoom}-{width}-{(webp ? 'w' : 'j')}\"";
        Response.Headers.CacheControl = image.Kind is "profile" or "stylist" or "stylist-portfolio" || User.Identity?.IsAuthenticated == true
            ? "private,no-store" : "public,max-age=300";
        Response.Headers.ETag = etag;
        Response.Headers.Vary = "Accept";
        if (Request.Headers.IfNoneMatch == etag) return StatusCode(304);
        var result = await images.RenderAsync(image, width, webp);
        return result is null ? NotFound() : File(result.Value.Bytes, result.Value.ContentType);
    }

    /// <summary>The uncropped picture, for the owner's crop editor. Signed-in staff of the same salon only.</summary>
    [HttpGet("media/{id:int}/source")]
    public async Task<IActionResult> Source(int id, int w = 1280)
    {
        var image = await db.ItemImages.AsNoTracking().IgnoreQueryFilters().SingleOrDefaultAsync(i => i.Id == id);
        if (image is null || !MayPreview(image)) return NotFound();
        var bytes = await images.SourceAsync(image, Math.Clamp(w, 160, 1600));
        Response.Headers.CacheControl = "private,no-store";
        return bytes is null ? NotFound() : File(bytes, "image/jpeg");
    }

    private async Task<bool> MayShowAsync(ItemImage image)
    {
        // Signed-in staff of the same salon may always preview their own pictures.
        if (MayPreview(image)) return true;
        if (image.Kind is "stylist" or "stylist-portfolio")
        {
            var visible = await db.Employees.IgnoreQueryFilters().AsNoTracking().AnyAsync(e =>
                e.Id == image.ItemId && e.TenantId == image.TenantId && e.IsActive && e.PublishStylistProfile
                && db.Branches.IgnoreQueryFilters().Any(b => b.Id == e.BranchId && b.TenantId == e.TenantId && b.IsActive)
                && db.Tenants.Any(t => t.Id == e.TenantId && t.Status == TenantStatus.Active && t.OnlineBookingEnabled), HttpContext.RequestAborted);
            if (!visible) return false;
            var subscription = await subscriptions.GetStatusAsync(image.TenantId);
            return subscription.AllowsChanges && subscription.Has(Features.OnlineBooking) && subscription.Has(Features.Appointments);
        }
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == image.TenantId && t.ShopEnabled && t.Status == TenantStatus.Active);
        if (salon is null) return false;
        switch (image.Kind)
        {
            case "product": return await db.Products.AsNoTracking().IgnoreQueryFilters().AnyAsync(p => p.Id == image.ItemId && p.TenantId == image.TenantId && p.IsActive && p.ShowOnline && !p.IsDeleted);
            case "service": return await db.Services.AsNoTracking().IgnoreQueryFilters().AnyAsync(s => s.Id == image.ItemId && s.TenantId == image.TenantId && s.IsActive && !s.IsDeleted);
            case "style": return await db.HairStyles.AsNoTracking().IgnoreQueryFilters().AnyAsync(s => s.Id == image.ItemId && s.TenantId == image.TenantId && s.IsActive);
            case "branch": return await db.Branches.AsNoTracking().IgnoreQueryFilters().AnyAsync(b => b.Id == image.ItemId && b.TenantId == image.TenantId && b.IsActive);
            case "banner": return true;
            case "profile":
                // A customer's picture is shown only to that customer.
                await HttpContext.AuthenticateAsync(BookController.Scheme);
                return CustomerCookieEvents.ForTenant(HttpContext, image.TenantId)?.Id == image.ItemId;
            default: return false;
        }
    }

    private bool MayPreview(ItemImage image) => User.Identity?.IsAuthenticated == true
        && User.FindFirstValue(ClaimNames.TenantId) == image.TenantId.ToString()
        && (image.Kind is not ("stylist" or "stylist-portfolio") || User.IsInRole(Roles.Owner))
        && (image.Kind != "profile" || User.IsInRole(Roles.Owner) || User.HasClaim(Permissions.ClaimType, Permissions.Customers));
}
