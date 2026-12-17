using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Controllers;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Shop.Controllers;

public record ProductCard(Product Product, int? ImageId, decimal Stock);
public record StyleGallery(IReadOnlyList<(HairStyle Style, int? Image)> Styles, IReadOnlyList<string> Categories,
    IReadOnlyList<string> Colors, string? Query, string? Gender, string? Category, string? Length, string? Color, bool Trending);
public record StyleDetails(HairStyle Style, IReadOnlyList<ItemImage> Images, SalonService? Service);

/// <summary>
/// The customer-facing shop at /shop/{salon}: its own look, home page, branch choice, services, hairstyles, products, cart and orders.
/// Customers sign in with the same account as online booking; nothing here reaches owner screens or other customers' data.
/// </summary>
[Area("Shop")]
[Route("shop/{slug}")]
public partial class ShopController(AppDbContext db, ShopService shop, PortalService portal, SubscriptionService subscriptions,
    SalonClock clock, IDataProtectionProvider protection, CustomerSignIn signIn) : Controller
{
    private Tenant _salon = null!;
    private Customer? _me;
    private Branch? _branch;
    private List<Branch> _branches = [];
    private bool _canOrder;

    private string CartCookie => $"sm_cart_{_salon.Id}";
    private string BranchCookie => $"sm_branch_{_salon.Id}";
    private IDataProtector Protector => protection.CreateProtector("shop-cart", _salon.Id.ToString());

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == RouteData.Values["slug"] as string && t.Status == TenantStatus.Active);
        if (salon is null) { context.Result = NotFound(); return; }
        HttpContext.Items[HttpTenantContext.PortalTenant] = salon.Id;
        (_salon, ViewBag.Salon) = (salon, salon);
        var status = await subscriptions.GetStatusAsync(salon.Id);
        if (!salon.ShopEnabled || !status.Has(Features.OnlineBooking) || !status.Has(Features.Inventory)) { context.Result = View("Closed"); return; }
        _canOrder = status.AllowsChanges;

        await HttpContext.AuthenticateAsync(BookController.Scheme);
        _me = CustomerCookieEvents.ForTenant(HttpContext, salon.Id);
        _branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Id).ToListAsync();
        // One branch is chosen for the customer; with several the remembered choice is used only while it is still an active branch.
        _branch = _branches.Count == 1 ? _branches[0] : _branches.FirstOrDefault(b => Request.Cookies[BranchCookie] == b.Id.ToString());
        var cart = ReadCart();
        (ViewBag.Me, ViewBag.Branch, ViewBag.Branches, ViewBag.CartCount, ViewBag.CanOrder) = (_me, _branch, _branches, cart.Sum(c => c.Quantity), _canOrder);
        ViewBag.Base = $"/shop/{salon.Slug}";
        ViewBag.Logo = (await db.Themes.AsNoTracking().Where(t => t.TenantId == salon.Id).Select(t => t.LogoFileId).FirstOrDefaultAsync());
        await next();
    }

    // ---- cart cookie: protected, tamper-proof, only product ids and quantities ----
    private List<CartRequest> ReadCart()
    {
        try
        {
            if (Request.Cookies[CartCookie] is { Length: > 0 and < 3000 } raw)
                return JsonSerializer.Deserialize<List<CartRequest>>(Protector.Unprotect(raw))?.Where(c => c.Quantity > 0).Take(ShopService.MaxLines).ToList() ?? [];
        }
        catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException) { }
        return [];
    }

    private void WriteCart(IEnumerable<CartRequest> lines) => Response.Cookies.Append(CartCookie, Protector.Protect(JsonSerializer.Serialize(lines.Take(ShopService.MaxLines).ToList())),
        new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, MaxAge = TimeSpan.FromDays(30), IsEssential = true });

    private IActionResult Back(string? returnUrl, string fallback) => returnUrl is not null && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : Redirect($"/shop/{_salon.Slug}{fallback}");

    // ---- pages ----
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var model = new ShopHome();
        var images = await db.ItemImages.AsNoTracking().ToListAsync();
        model.Banners = images.Where(i => i.Kind == "banner").OrderBy(i => i.SortOrder).Select(i => i.Id).ToList();
        var styles = await db.HairStyles.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync();
        model.Popular = styles.Where(s => s.IsPopular).Take(8).Select(s => (s, images.FirstOrDefault(i => i.Kind == "style" && i.ItemId == s.Id)?.Id)).ToList();
        model.Trending = styles.Where(s => s.IsTrending).Take(8).Select(s => (s, images.FirstOrDefault(i => i.Kind == "style" && i.ItemId == s.Id)?.Id)).ToList();
        var services = await VisibleServicesAsync();
        model.Services = services.OrderByDescending(s => s.IsFeatured).ThenBy(s => s.Category).Take(8).Select(s => (s, images.FirstOrDefault(i => i.Kind == "service" && i.ItemId == s.Id)?.Id)).ToList();
        model.Categories = services.GroupBy(s => s.Category).Select(g => (g.Key, g.Count())).OrderBy(c => c.Key).ToList();
        model.Offers = services.Where(s => s.DiscountPercent > 0).Take(4).ToList();
        model.Plans = await db.MembershipPlans.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Price).Take(3).ToListAsync();
        if (_branch is not null)
        {
            var products = await shop.VisibleProducts(_branch.Id).OrderByDescending(p => p.IsFeatured).ThenBy(p => p.Name).Take(8).ToListAsync();
            var stock = await shop.StockAsync(_branch.Id, products.Select(p => p.Id));
            model.Products = products.Select(p => new ProductCard(p, images.Where(i => i.Kind == "product" && i.ItemId == p.Id).OrderBy(i => i.SortOrder).FirstOrDefault()?.Id, stock.GetValueOrDefault(p.Id))).ToList();
            model.RecentProducts = await ProductCardsAsync(ReadRecentProducts());
        }
        model.BranchImages = images.Where(i => i.Kind == "branch").ToDictionary(i => i.ItemId, i => i.Id);
        model.Reviews = await db.Reviews.AsNoTracking().Where(r => r.Rating >= 4 && r.Comment != null).OrderByDescending(r => r.Id).Take(3).Select(r => new { r.Rating, r.Comment, Name = r.Customer!.FullName }).ToListAsync()
            .ContinueWith(t => t.Result.Select(r => (r.Name.Split(' ')[0], r.Rating, r.Comment!)).ToList());
        return View(model);
    }

    private async Task<List<SalonService>> VisibleServicesAsync()
    {
        var local = _branch is null ? [] : await db.ServiceBranches.AsNoTracking().Where(x => x.BranchId == _branch.Id).ToDictionaryAsync(x => x.ServiceId);
        var services = (await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync())
            .Where(s => local.GetValueOrDefault(s.Id)?.Available ?? true).ToList();
        foreach (var s in services) s.Price = local.GetValueOrDefault(s.Id)?.Price ?? s.Price;
        return services;
    }

    [HttpGet("services")]
    public async Task<IActionResult> Services(string? category)
    {
        var services = await VisibleServicesAsync();
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "service").ToListAsync();
        ViewBag.Categories = services.Select(s => s.Category).Distinct().Order().ToList();
        ViewBag.Category = category;
        return View(services.Where(s => string.IsNullOrEmpty(category) || s.Category == category).Select(s => (s, images.FirstOrDefault(i => i.ItemId == s.Id)?.Id)).ToList());
    }

    [HttpGet("styles")]
    public async Task<IActionResult> Styles(string? gender, string? q, string? category, string? length, string? color,
        bool trending = false, CancellationToken ct = default)
    {
        q = q?.Trim();
        if (q?.Length > 100 || category?.Length > 60 || color?.Length > 60) return BadRequest();
        var gallery = db.HairStyles.AsNoTracking().Where(s => s.IsActive);
        var categories = await gallery.Where(s => s.Category != null).Select(s => s.Category!).Distinct().OrderBy(value => value).ToListAsync(ct);
        var colors = await gallery.Where(s => s.HairColor != null).Select(s => s.HairColor!).Distinct().OrderBy(value => value).ToListAsync(ct);
        if (gender is "Male" or "Female") gallery = gallery.Where(s => s.Gender == gender || s.Gender == "Unisex");
        if (gender == "Unisex") gallery = gallery.Where(s => s.Gender == gender);
        if (!string.IsNullOrEmpty(q)) gallery = gallery.Where(s => s.Name.Contains(q) || s.Description != null && s.Description.Contains(q));
        if (!string.IsNullOrEmpty(category)) gallery = gallery.Where(s => s.Category == category);
        if (!string.IsNullOrEmpty(length)) gallery = gallery.Where(s => s.HairLength == length);
        if (!string.IsNullOrEmpty(color)) gallery = gallery.Where(s => s.HairColor == color);
        if (trending) gallery = gallery.Where(s => s.IsTrending);
        var styles = await gallery.OrderByDescending(s => s.IsTrending).ThenBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync(ct);
        var ids = styles.Select(style => style.Id).ToList();
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "style" && ids.Contains(i.ItemId))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync(ct);
        var first = images.GroupBy(i => i.ItemId).ToDictionary(group => group.Key, group => (int?)group.First().Id);
        return View(new StyleGallery(styles.Select(style => (style, first.GetValueOrDefault(style.Id))).ToList(), categories, colors,
            q, gender, category, length, color, trending));
    }

    [HttpGet("style/{id:int}")]
    public async Task<IActionResult> Style(int id, CancellationToken ct)
    {
        var style = await db.HairStyles.AsNoTracking().SingleOrDefaultAsync(value => value.Id == id && value.IsActive, ct);
        if (style is null) return NotFound();
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "style" && i.ItemId == id)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync(ct);
        var service = style.ServiceId is null ? null : (await VisibleServicesAsync()).SingleOrDefault(s => s.Id == style.ServiceId);
        return View(new StyleDetails(style, images, service));
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products(string? q, string? category, string sort = "featured", decimal? min = null, decimal? max = null, bool inStock = false, int page = 1)
    {
        var screen = new ProductsScreen { Q = q, Category = category, Sort = sort, Min = min, Max = max, InStock = inStock, Page = Math.Max(1, page) };
        if (_branch is null) return View(screen);
        var query = inStock ? shop.InStockProducts(_branch.Id) : shop.VisibleProducts(_branch.Id);
        screen.Categories = await query.Where(p => p.Category != null).Select(p => p.Category!).Distinct().OrderBy(c => c).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.Name.Contains(q.Trim()) || (p.Category != null && p.Category.Contains(q.Trim())) || (p.Description != null && p.Description.Contains(q.Trim())));
        if (!string.IsNullOrEmpty(category)) query = query.Where(p => p.Category == category);
        if (min is decimal lo) query = query.Where(p => p.SellingPrice >= lo);
        if (max is decimal hi) query = query.Where(p => p.SellingPrice <= hi);
        query = sort switch { "low" => query.OrderBy(p => p.SellingPrice), "high" => query.OrderByDescending(p => p.SellingPrice), "name" => query.OrderBy(p => p.Name), _ => query.OrderByDescending(p => p.IsFeatured).ThenBy(p => p.Name) };
        screen.Total = await query.CountAsync();
        var products = await query.Skip((screen.Page - 1) * ProductsScreen.PageSize).Take(ProductsScreen.PageSize).ToListAsync();
        var ids = products.Select(p => p.Id).ToList();
        var stock = await shop.StockAsync(_branch.Id, ids);
        var images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "product" && ids.Contains(i.ItemId)).OrderBy(i => i.SortOrder).ToListAsync();
        screen.Items = products.Select(p => new ProductCard(p, images.FirstOrDefault(i => i.ItemId == p.Id)?.Id, stock.GetValueOrDefault(p.Id))).ToList();
        return View(screen);
    }

    [HttpGet("product/{id:int}")]
    public async Task<IActionResult> Product(int id)
    {
        if (_branch is null) return Redirect($"/shop/{_salon.Slug}/products");
        var product = await shop.VisibleProducts(_branch.Id).SingleOrDefaultAsync(p => p.Id == id);
        if (product is null) return View("NotAvailable");
        RememberProduct(id);
        ViewBag.Saved = _me is not null && await db.SavedProducts.AnyAsync(row => row.CustomerId == _me.Id && row.ProductId == id);
        ViewBag.Stock = (await shop.StockAsync(_branch.Id, [id])).GetValueOrDefault(id);
        ViewBag.Images = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "product" && i.ItemId == id).OrderBy(i => i.SortOrder).ToListAsync();
        var related = await shop.VisibleProducts(_branch.Id).Where(p => p.Id != id && p.Category == product.Category)
            .OrderBy(p => p.Name).ThenBy(p => p.Id).Take(4).Select(p => p.Id).ToListAsync();
        ViewBag.Related = await ProductCardsAsync(related);
        return View(product);
    }

    [HttpGet("branches")]
    public async Task<IActionResult> Branches(double? lat, double? lng, string? q)
    {
        // The position is used only for this request to sort the list; it is neither stored nor logged.
        if (lat is < -90 or > 90 || lng is < -180 or > 180) return BadRequest();
        return Json(await shop.BranchesAsync(lat, lng, q));
    }

    [HttpPost("branch")]
    public async Task<IActionResult> ChooseBranch(int branchId, string? returnUrl)
    {
        var branch = _branches.FirstOrDefault(b => b.Id == branchId) ?? throw new BusinessException("That branch is not available.");
        Response.Cookies.Append(BranchCookie, branch.Id.ToString(), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, MaxAge = TimeSpan.FromDays(180), IsEssential = true });
        // The cart is checked again for the new branch: lines not sold there are removed and the customer is told.
        var cart = ReadCart();
        if (cart.Count > 0)
        {
            var checkedCart = await shop.CheckAsync(branch.Id, cart, keepProblems: false);
            WriteCart(checkedCart.Lines.Select(l => new CartRequest(l.ProductId, l.Quantity)));
            if (checkedCart.Removed.Count > 0) TempData["Error"] = "Your cart was updated for " + branch.Name + ": " + string.Join("; ", checkedCart.Removed) + ".";
        }
        return Back(returnUrl, "");
    }
}

public class ShopHome
{
    public List<int> Banners { get; set; } = [];
    public List<(HairStyle Style, int? Image)> Popular { get; set; } = [];
    public List<(HairStyle Style, int? Image)> Trending { get; set; } = [];
    public List<(SalonService Service, int? Image)> Services { get; set; } = [];
    public List<(string Name, int Count)> Categories { get; set; } = [];
    public List<SalonService> Offers { get; set; } = [];
    public List<MembershipPlan> Plans { get; set; } = [];
    public List<ProductCard> Products { get; set; } = [];
    public IReadOnlyList<ProductCard> RecentProducts { get; set; } = [];
    public Dictionary<int, int> BranchImages { get; set; } = [];
    public List<(string Name, int Rating, string Comment)> Reviews { get; set; } = [];
}

public class ProductsScreen
{
    public const int PageSize = 12;
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string Sort { get; set; } = "featured";
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
    public bool InStock { get; set; }
    public int Page { get; set; } = 1;
    public int Total { get; set; }
    public List<string> Categories { get; set; } = [];
    public List<ProductCard> Items { get; set; } = [];
}

/// <summary>What the shared picture partial needs: the stored picture (or none), its kind (which fixes the ratio) and sizing hints.</summary>
public record ImgModel(int? Id, string Kind, string Alt, string Sizes = "(min-width: 992px) 25vw, 50vw", string Css = "", bool Eager = false, bool Zoomable = false);
