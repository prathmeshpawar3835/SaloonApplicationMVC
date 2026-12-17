using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public class StyleInput
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public string Gender { get; set; } = "Unisex";
    public int? ServiceId { get; set; }
    public bool IsPopular { get; set; }
    public bool IsTrending { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public string? Category { get; set; }
    public string? HairLength { get; set; }
    public string? HairColor { get; set; }
}

public record StorefrontScreen(string Tab, Tenant Salon, IReadOnlyList<Product> Products, IReadOnlyList<ProductBranch> Listed, IReadOnlyList<Branch> Branches,
    IReadOnlyList<SalonService> Services, IReadOnlyList<HairStyle> Styles, IReadOnlyList<ItemImage> Images, string BaseUrl, IReadOnlyList<SalonMitra.Domain.Entities.Employee> Staff);

/// <summary>The owner's control of the customer shop: what shows, where it shows, and its pictures. Prices, stock and names stay in the usual Products and Services screens.</summary>
[RequireFeature(Features.OnlineBooking)]
public class StorefrontController(AppDbContext db, ImageService images, ITenantContext tenant) : OwnerController
{
    public async Task<IActionResult> Index(string tab = "products")
    {
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenant.TenantId);
        var baseUrl = $"{Request.Scheme}://{Request.Host}/shop/{salon.Slug}";
        return View(new StorefrontScreen(tab, salon, await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).ToListAsync(), await db.ProductBranches.AsNoTracking().ToListAsync(),
            await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Id).ToListAsync(), await db.Services.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(),
            await db.HairStyles.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync(), await db.ItemImages.AsNoTracking().OrderBy(i => i.SortOrder).ToListAsync(), baseUrl,
            await db.Employees.AsNoTracking().Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync()));
    }

    private IActionResult Back(string tab, string message) { TempData["Success"] = message; return RedirectToAction(nameof(Index), new { tab }); }

    [HttpPost]
    public async Task<IActionResult> Open(bool shopEnabled)
    {
        var salon = await db.Tenants.SingleAsync(t => t.Id == tenant.TenantId);
        if (shopEnabled && await db.Branches.CountAsync(b => b.IsActive) == 0) throw new BusinessException("Add an active branch first.");
        salon.ShopEnabled = shopEnabled;
        db.Audit("Settings changes", "Customer shop " + (shopEnabled ? "opened" : "closed"));
        await db.SaveChangesAsync();
        return Back("settings", shopEnabled ? "Your shop is open to customers." : "Your shop is closed. Customers see a closed page.");
    }

    [HttpPost]
    public async Task<IActionResult> Product(int id, bool showOnline, bool isFeatured, string? description, List<int> branchIds)
    {
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == id) ?? throw new BusinessException("Product not found.");
        var valid = await db.Branches.Where(b => b.IsActive && branchIds.Contains(b.Id)).Select(b => b.Id).ToListAsync();
        if (showOnline && valid.Count == 0) throw new BusinessException("Choose at least one branch where this product is sold online.");
        if (description is { Length: > 1000 }) throw new BusinessException("Keep the description to 1000 characters.");
        (product.ShowOnline, product.IsFeatured, product.Description) = (showOnline, isFeatured, string.IsNullOrWhiteSpace(description) ? null : description.Trim());
        var rows = await db.ProductBranches.Where(p => p.ProductId == id).ToListAsync();
        db.ProductBranches.RemoveRange(rows.Where(r => !valid.Contains(r.BranchId)));
        foreach (var b in valid.Where(b => rows.All(r => r.BranchId != b))) db.ProductBranches.Add(new ProductBranch { ProductId = id, BranchId = b });
        await db.SaveChangesAsync();
        return Back("products", $"{product.Name} saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Service(int id, bool isFeatured)
    {
        var service = await db.Services.SingleOrDefaultAsync(s => s.Id == id) ?? throw new BusinessException("Service not found.");
        service.IsFeatured = isFeatured;
        await db.SaveChangesAsync();
        return Back("services", $"{service.Name} saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Style(StyleInput i)
    {
        var name = (i.Name ?? "").Trim();
        if (name.Length is 0 or > 80) throw new BusinessException("Enter a style name of up to 80 characters.");
        if (i.Description is { Length: > 500 }) throw new BusinessException("Keep the description to 500 characters.");
        if (i.Gender is not ("Male" or "Female" or "Unisex")) throw new BusinessException("Choose Male, Female or Unisex.");
        if (!string.IsNullOrWhiteSpace(i.HairLength) && i.HairLength is not ("Short" or "Medium" or "Long")) throw new BusinessException("Choose Short, Medium or Long.");
        if (i.Category is { Length: > 40 } || i.HairColor is { Length: > 30 }) throw new BusinessException("Keep the category to 40 characters and the colour to 30.");
        if (i.ServiceId is int sid && !await db.Services.AnyAsync(s => s.Id == sid)) throw new BusinessException("That service does not exist.");
        var style = i.Id == 0 ? new HairStyle() : await db.HairStyles.SingleOrDefaultAsync(s => s.Id == i.Id) ?? throw new BusinessException("Style not found.");
        (style.Name, style.Description, style.Gender, style.ServiceId) = (name, string.IsNullOrWhiteSpace(i.Description) ? null : i.Description.Trim(), i.Gender, i.ServiceId);
        (style.Category, style.HairLength, style.HairColor) = (Cut(i.Category, 40), string.IsNullOrWhiteSpace(i.HairLength) ? null : i.HairLength, Cut(i.HairColor, 30));
        (style.IsPopular, style.IsTrending, style.IsActive, style.SortOrder) = (i.IsPopular, i.IsTrending, i.IsActive, Math.Clamp(i.SortOrder, 0, 999));
        if (i.Id == 0) db.HairStyles.Add(style);
        await db.SaveChangesAsync();
        return Back("styles", $"{name} saved. Add its pictures below.");
    }

    [HttpPost]
    public async Task<IActionResult> Stylist(int id, bool showOnline, string? bio, int? experienceYears)
    {
        var person = await db.Employees.SingleOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException("Staff member not found.");
        if (bio is { Length: > 400 }) throw new BusinessException("Keep the introduction to 400 characters.");
        if (experienceYears is < 0 or > 60) throw new BusinessException("Enter experience between 0 and 60 years.");
        (person.ShowOnline, person.Bio, person.ExperienceYears) = (showOnline, Cut(bio, 400), experienceYears);
        db.Audit("Settings changes", $"Stylist {person.FullName} {(showOnline ? "shown on" : "hidden from")} the customer site");
        await db.SaveChangesAsync();
        return Back("stylists", $"{person.FullName} saved.");
    }

    [HttpPost]
    public async Task<IActionResult> DeleteStyle(int id)
    {
        var style = await db.HairStyles.SingleOrDefaultAsync(s => s.Id == id) ?? throw new BusinessException("Style not found.");
        foreach (var image in await db.ItemImages.Where(i => i.Kind == "style" && i.ItemId == id).Select(i => i.Id).ToListAsync()) await images.DeleteAsync(image);
        db.HairStyles.Remove(style);
        await db.SaveChangesAsync();
        return Back("styles", "Style deleted.");
    }

    [HttpPost]
    public async Task<IActionResult> Branch(int id, double? latitude, double? longitude, string? city, string? area)
    {
        var branch = await db.Branches.SingleOrDefaultAsync(b => b.Id == id) ?? throw new BusinessException("Branch not found.");
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180 || (latitude is null) != (longitude is null)) throw new BusinessException("Enter both a latitude (-90 to 90) and a longitude (-180 to 180), or leave both empty.");
        (branch.Latitude, branch.Longitude) = (latitude, longitude);
        (branch.City, branch.Area) = (Cut(city, 60), Cut(area, 60));
        await db.SaveChangesAsync();
        return Back("branches", $"{branch.Name} saved.");
    }

    private static string? Cut(string? text, int max) => string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(max, text.Trim().Length)];

    // ---- pictures (called by the drag-and-drop panel in media.js) ----
    private async Task CheckItemAsync(string kind, int itemId)
    {
        var ok = kind switch
        {
            "product" => await db.Products.AnyAsync(p => p.Id == itemId),
            "service" => await db.Services.AnyAsync(s => s.Id == itemId),
            "style" => await db.HairStyles.AnyAsync(s => s.Id == itemId),
            "branch" => await db.Branches.AnyAsync(b => b.Id == itemId),
            "stylist" => await db.Employees.AnyAsync(e => e.Id == itemId),
            "banner" => itemId == 0,
            _ => false
        };
        if (!ok) throw new BusinessException("That item does not exist.");
    }

    [HttpPost]
    public async Task<IActionResult> Upload(string kind, int itemId, IFormFile file, decimal fx = .5m, decimal fy = .5m, decimal zoom = 1m, string? alt = null)
    {
        await CheckItemAsync(kind, itemId);
        if (file is null || file.Length == 0) throw new BusinessException("Choose a picture.");
        await using var stream = file.OpenReadStream();
        var image = await images.AddAsync(kind, itemId, file.FileName, stream, fx, fy, zoom, alt);
        return Json(new { id = image.Id });
    }

    [HttpPost]
    public async Task<IActionResult> EditImage(int id, decimal fx, decimal fy, decimal zoom, string? alt, int? sortOrder)
    {
        var kind = await db.ItemImages.Where(i => i.Id == id).Select(i => i.Kind).SingleOrDefaultAsync() ?? throw new BusinessException("Picture not found.");
        if (kind == "profile") throw new BusinessException("A customer's own picture is theirs to change.");
        await images.UpdateAsync(id, fx, fy, zoom, alt, sortOrder);
        return Json(new { ok = true });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteImage(int id)
    {
        var kind = await db.ItemImages.Where(i => i.Id == id).Select(i => i.Kind).SingleOrDefaultAsync() ?? throw new BusinessException("Picture not found.");
        if (kind == "profile") throw new BusinessException("A customer's own picture is theirs to change.");
        await images.DeleteAsync(id);
        return Json(new { ok = true });
    }
}
