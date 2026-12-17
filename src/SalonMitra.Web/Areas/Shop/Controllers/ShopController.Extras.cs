using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Controllers;

namespace SalonMitra.Web.Areas.Shop.Controllers;

public record StylistCard(SalonMitra.Domain.Entities.Employee Person, int? ImageId, double? Rating, int Reviews, bool Favourite);
public record StylistScreen(StylistCard Card, IReadOnlyList<int> Portfolio, IReadOnlyList<SalonService> Services, IReadOnlyList<string> Comments);
public record FavouriteScreen(IReadOnlyList<(HairStyle Style, int? Image)> Styles, IReadOnlyList<ProductCard> Products, IReadOnlyList<StylistCard> Stylists, IReadOnlyList<ProductCard> Recent);

public partial class ShopController
{
    private string RecentCookie => $"sm_recent_{_salon.Id}";

    private async Task<HashSet<int>> FavouriteIdsAsync(string kind) => _me is null ? [] :
        (await db.Favourites.AsNoTracking().Where(f => f.CustomerId == _me.Id && f.Kind == kind).Select(f => f.ItemId).ToListAsync()).ToHashSet();

    private async Task<List<StylistCard>> StylistCardsAsync(IEnumerable<int>? only = null)
    {
        var query = db.Employees.AsNoTracking().Where(e => e.IsActive && e.ShowOnline);
        if (only is not null) { var ids = only.ToList(); query = query.Where(e => ids.Contains(e.Id)); }
        var people = await query.OrderBy(e => e.FullName).ToListAsync();
        var ids2 = people.Select(p => p.Id).ToList();
        var photos = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "stylist" && ids2.Contains(i.ItemId)).OrderBy(i => i.SortOrder).ToListAsync();
        var ratings = await db.Reviews.AsNoTracking().Where(r => ids2.Contains(r.EmployeeId)).GroupBy(r => r.EmployeeId).Select(g => new { g.Key, Avg = g.Average(r => (double)r.Rating), N = g.Count() }).ToDictionaryAsync(x => x.Key);
        var favs = await FavouriteIdsAsync("stylist");
        return people.Select(p => new StylistCard(p, photos.FirstOrDefault(i => i.ItemId == p.Id)?.Id, ratings.TryGetValue(p.Id, out var r) ? Math.Round(r.Avg, 1) : null, ratings.TryGetValue(p.Id, out var r2) ? r2.N : 0, favs.Contains(p.Id))).ToList();
    }

    [HttpGet("stylists")]
    public async Task<IActionResult> Stylists() => View(await StylistCardsAsync());

    [HttpGet("stylists/{id:int}")]
    public async Task<IActionResult> Stylist(int id)
    {
        var card = (await StylistCardsAsync([id])).FirstOrDefault();
        if (card is null) return View("NotAvailable");
        var portfolio = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "stylist" && i.ItemId == id).OrderBy(i => i.SortOrder).Select(i => i.Id).ToListAsync();
        var services = (await VisibleServicesAsync()).Where(s => card.Person.CanPerform([s.Id])).ToList();
        var comments = await db.Reviews.AsNoTracking().Where(r => r.EmployeeId == id && r.Comment != null && r.Comment != "").OrderByDescending(r => r.Id).Take(5).Select(r => r.Comment!).ToListAsync();
        return View(new StylistScreen(card, portfolio, services, comments));
    }

    [HttpPost("favourite")]
    public async Task<IActionResult> Favourite(string kind, int itemId, string? returnUrl)
    {
        var back = returnUrl is not null && returnUrl.StartsWith($"/shop/{_salon.Slug}") && !returnUrl.StartsWith("//") ? returnUrl : $"/shop/{_salon.Slug}/favourites";
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString(back)}");
        var exists = kind switch
        {
            "product" => await db.Products.AnyAsync(p => p.Id == itemId && p.IsActive && p.ShowOnline),
            "style" => await db.HairStyles.AnyAsync(s => s.Id == itemId && s.IsActive),
            "stylist" => await db.Employees.AnyAsync(e => e.Id == itemId && e.IsActive && e.ShowOnline),
            _ => false
        };
        if (!exists) throw new BusinessException("That item is not available.");
        var found = await db.Favourites.FirstOrDefaultAsync(f => f.CustomerId == _me.Id && f.Kind == kind && f.ItemId == itemId);
        if (found is null) db.Favourites.Add(new Favourite { CustomerId = _me.Id, Kind = kind, ItemId = itemId });
        else db.Favourites.Remove(found);
        await db.SaveChangesAsync();
        TempData["Success"] = found is null ? "Saved to your favourites." : "Removed from your favourites.";
        return Redirect(back);
    }

    [HttpGet("favourites")]
    public async Task<IActionResult> Favourites()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/favourites")}");
        var favs = await db.Favourites.AsNoTracking().Where(f => f.CustomerId == _me.Id).ToListAsync();
        int[] Ids(string k) => favs.Where(f => f.Kind == k).Select(f => f.ItemId).ToArray();
        var styleIds = Ids("style");
        var styleImages = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "style" && styleIds.Contains(i.ItemId)).ToListAsync();
        var styles = (await db.HairStyles.AsNoTracking().Where(s => s.IsActive && styleIds.Contains(s.Id)).ToListAsync()).Select(s => (s, styleImages.Where(i => i.ItemId == s.Id).OrderBy(i => i.SortOrder).FirstOrDefault()?.Id)).ToList();
        var recentIds = (Request.Cookies[RecentCookie] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).Take(8).ToArray();
        return View(new FavouriteScreen(styles, await CardsAsync(Ids("product")), await StylistCardsAsync(Ids("stylist")), await CardsAsync(recentIds)));
    }

    /// <summary>Product cards for ids that this branch still sells.</summary>
    private async Task<List<ProductCard>> CardsAsync(int[] ids)
    {
        if (_branch is null || ids.Length == 0) return [];
        var products = await shop.VisibleProducts(_branch.Id).Where(p => ids.Contains(p.Id)).ToListAsync();
        var stock = await shop.StockAsync(_branch.Id, products.Select(p => p.Id));
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "product" && ids.Contains(i.ItemId)).OrderBy(i => i.SortOrder).ToListAsync();
        return ids.Select(id => products.FirstOrDefault(p => p.Id == id)).OfType<Product>().Select(p => new ProductCard(p, images.FirstOrDefault(i => i.ItemId == p.Id)?.Id, stock.GetValueOrDefault(p.Id))).ToList();
    }

    private void RememberViewed(int productId)
    {
        var list = (Request.Cookies[RecentCookie] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Where(x => x != productId.ToString()).Take(7).Prepend(productId.ToString());
        Response.Cookies.Append(RecentCookie, string.Join(',', list), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, MaxAge = TimeSpan.FromDays(30), Path = $"/shop/{_salon.Slug}" });
    }

    // ---- privacy: own data download, sign out everywhere, delete request ----
    [HttpGet("account/export")]
    public async Task<IActionResult> Export()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        var appts = await db.Appointments.AsNoTracking().Where(a => a.CustomerId == _me.Id).OrderByDescending(a => a.Id).Select(a => new { a.Id, Start = a.StartUtc, Status = a.Status.ToString(), a.Notes }).ToListAsync();
        var orders = await db.ShopOrders.AsNoTracking().Where(o => o.CustomerId == _me.Id).OrderByDescending(o => o.Id).Select(o => new { o.Number, o.Total, Status = o.Status.ToString(), o.CreatedDate }).ToListAsync();
        var favs = await db.Favourites.AsNoTracking().Where(f => f.CustomerId == _me.Id).Select(f => new { f.Kind, f.ItemId }).ToListAsync();
        var data = new { Salon = _salon.Name, Profile = new { _me.FullName, _me.Mobile, _me.Email, _me.MarketingOptIn }, Appointments = appts, ShopOrders = orders, Favourites = favs, ExportedUtc = clock.UtcNow };
        db.Audit("Customer data", $"Customer {_me.Id} downloaded their data");
        await db.SaveChangesAsync();
        return File(JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true }), "application/json", "my-data.json");
    }

    [HttpPost("account/logout-all")]
    public async Task<IActionResult> LogoutAll()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        var me = await db.Customers.SingleAsync(c => c.Id == _me.Id);
        me.SessionVersion++;
        await db.SaveChangesAsync();
        await HttpContext.SignOutAsync(BookController.Scheme);
        TempData["Success"] = "You were signed out on every device.";
        return Redirect($"/shop/{_salon.Slug}/login");
    }

    [HttpPost("account/delete-request"), EnableRateLimiting("login")]
    public async Task<IActionResult> DeleteRequest(string? note)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        if (await db.DataRequests.AnyAsync(r => r.CustomerId == _me.Id && r.Status == "Open")) throw new BusinessException("You already have an open request. The salon will contact you.");
        db.DataRequests.Add(new DataRequest { CustomerId = _me.Id, Kind = "delete", Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(300, note.Trim().Length)] });
        db.Audit("Customer data", $"Customer {_me.Id} asked for deletion");
        await db.SaveChangesAsync();
        TempData["Success"] = "Your request was sent to the salon. They will review it; bills they must keep by law may be retained.";
        return Redirect($"/shop/{_salon.Slug}/account");
    }
}

public partial class ShopController
{
    // ---- installable app (PWA) ----
    [HttpGet("manifest.webmanifest")]
    public IActionResult Manifest() => Content(JsonSerializer.Serialize(new
    {
        name = _salon.Name, short_name = _salon.Name.Length > 12 ? _salon.Name[..12] : _salon.Name,
        start_url = $"/shop/{_salon.Slug}", scope = $"/shop/{_salon.Slug}/", display = "standalone", background_color = "#f6f4fb", theme_color = "#5b3fa6",
        icons = new[] { new { src = "/icons/icon.svg", sizes = "any", type = "image/svg+xml", purpose = "any" } }
    }), "application/manifest+json");

    /// <summary>Keeps only public pictures and styles for speed and shows a plain page when offline. Pages, carts, orders and accounts are never stored.</summary>
    [HttpGet("sw.js")]
    public IActionResult ServiceWorker()
    {
        Response.Headers.CacheControl = "no-cache";
        var offline = $"/shop/{_salon.Slug}/offline";
        return Content($$"""
const V = 'sm-shop-v1', OFFLINE = '{{offline}}';
self.addEventListener('install', e => { e.waitUntil(caches.open(V).then(c => c.add(OFFLINE)).then(() => self.skipWaiting())); });
self.addEventListener('activate', e => { e.waitUntil(caches.keys().then(k => Promise.all(k.filter(x => x !== V).map(x => caches.delete(x)))).then(() => self.clients.claim())); });
self.addEventListener('fetch', e => {
  const r = e.request, u = new URL(r.url);
  if (r.method !== 'GET' || u.origin !== location.origin) return;
  if (r.mode === 'navigate') { e.respondWith(fetch(r).catch(() => caches.match(OFFLINE))); return; }
  if (/^/(css|js|img|icons)//.test(u.pathname)) e.respondWith(caches.open(V).then(c => c.match(r).then(hit => hit || fetch(r).then(res => { if (res.ok) c.put(r, res.clone()); return res; }))));
});
""", "text/javascript");
    }

    [HttpGet("offline")]
    public IActionResult Offline() => Content($"<!doctype html><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Offline</title><body style=\"font-family:system-ui;display:grid;place-items:center;min-height:90vh;text-align:center;padding:1rem\"><div><h1>You are offline</h1><p>Check your connection and try again. Your cart and orders are kept safely on the server.</p><p><a href=\"/shop/{System.Net.WebUtility.HtmlEncode(_salon.Slug)}\">Try again</a></p></div></body>", "text/html");
}
