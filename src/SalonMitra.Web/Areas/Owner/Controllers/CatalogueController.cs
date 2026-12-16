using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record CatalogueScreen(IReadOnlyList<Category> Categories, IReadOnlyList<StoredFile> Gallery);
public record BranchPriceRow(Branch Branch, decimal? Price, bool Available);
public record PricingScreen(SalonService Service, IReadOnlyList<BranchPriceRow> Rows);
public record LabelRow(string Name, string Code, string Price, string Barcode, string Qr);

/// <summary>Category masters, the public gallery, branch prices and printable labels.</summary>
[Authorize(Policy = "perm:services")]
public class CatalogueController(AppDbContext db, FileService files, SubscriptionService subscriptions) : SalonController
{
    public static readonly string[] Kinds = ["service", "product", "expense"];

    public async Task<IActionResult> Index() => View(new CatalogueScreen(
        await db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(),
        await db.Files.AsNoTracking().Where(f => f.TenantId == TenantId && f.Kind == FileKinds.Gallery).OrderByDescending(f => f.Id).ToListAsync()));

    [HttpPost]
    public async Task<IActionResult> AddCategory(string kind, string? name)
    {
        if (!Kinds.Contains(kind) || string.IsNullOrWhiteSpace(name) || name.Trim().Length > 60) throw new BusinessException("Enter a category name of up to 60 characters.");
        if (await db.Categories.AnyAsync(c => c.Kind == kind && c.Name == name.Trim())) throw new BusinessException("That category already exists.");
        db.Categories.Add(new Category { Kind = kind, Name = name.Trim() });
        await db.SaveChangesAsync();
        return Done("Category added.");
    }

    /// <summary>Renaming also renames it on the services, products or expenses that use it.</summary>
    [HttpPost]
    public async Task<IActionResult> RenameCategory(int id, string? name)
    {
        var category = await db.Categories.SingleOrDefaultAsync(c => c.Id == id);
        if (category is null) return NotFound();
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 60) throw new BusinessException("Enter a category name of up to 60 characters.");
        var (old, fresh) = (category.Name, name.Trim());
        category.Name = fresh;
        await db.SaveChangesAsync();
        if (category.Kind == "service") await db.Services.Where(s => s.Category == old).ExecuteUpdateAsync(u => u.SetProperty(s => s.Category, fresh));
        if (category.Kind == "product") await db.Products.Where(p => p.Category == old).ExecuteUpdateAsync(u => u.SetProperty(p => p.Category, fresh));
        if (category.Kind == "expense") await db.Expenses.Where(e => e.Category == old).ExecuteUpdateAsync(u => u.SetProperty(e => e.Category, fresh));
        return Done("Category renamed.");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveCategory(int id) =>
        await db.Categories.Where(c => c.Id == id).ExecuteDeleteAsync() == 0 ? NotFound() : Done("Category removed. Items keep their wording.");

    [HttpPost]
    public async Task<IActionResult> Upload(IFormFile? image)
    {
        if (image is null) throw new BusinessException("Choose a picture.");
        var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
        await files.SaveAsync(TenantId, FileKinds.Gallery, null, image.FileName, image.OpenReadStream(), limit);
        return Done("Picture added to your booking page.");
    }

    [HttpPost]
    public async Task<IActionResult> RemovePicture(int id)
    {
        if (!await db.Files.AnyAsync(f => f.Id == id && f.TenantId == TenantId && f.Kind == FileKinds.Gallery)) return NotFound();
        await files.DeleteAsync(id, TenantId);
        return Done("Picture removed.");
    }

    public async Task<IActionResult> Pricing(int id)
    {
        var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id);
        if (service is null) return NotFound();
        var local = await db.ServiceBranches.AsNoTracking().Where(x => x.ServiceId == id).ToDictionaryAsync(x => x.BranchId);
        var branches = await db.Branches.AsNoTracking().OrderBy(b => b.Name).ToListAsync();
        return View(new PricingScreen(service, branches.Select(b => new BranchPriceRow(b, local.GetValueOrDefault(b.Id)?.Price, local.GetValueOrDefault(b.Id)?.Available ?? true)).ToList()));
    }

    [HttpPost]
    public async Task<IActionResult> Pricing(int id, int branchId, decimal? price, bool available)
    {
        if (!await db.Services.AnyAsync(s => s.Id == id) || !await db.Branches.AnyAsync(b => b.Id == branchId)) return NotFound();
        if (price < 0) throw new BusinessException("A price cannot be negative.");
        var row = await db.ServiceBranches.SingleOrDefaultAsync(x => x.ServiceId == id && x.BranchId == branchId);
        if (row is null) db.ServiceBranches.Add(row = new ServiceBranch { ServiceId = id, BranchId = branchId });
        (row.Price, row.Available) = (price, available);
        db.Audit("Settings changes", $"Branch price for service {id}");
        await db.SaveChangesAsync();
        TempData["Success"] = "Saved.";
        return RedirectToAction(nameof(Pricing), new { id });
    }

    [Authorize(Policy = "perm:inventory")]
    public async Task<IActionResult> Labels(int? productId, int copies = 8)
    {
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive && (productId == null || p.Id == productId)).OrderBy(p => p.Name).Take(200).ToListAsync();
        copies = productId is null ? 1 : Math.Clamp(copies, 1, 60);
        var rows = products.SelectMany(p =>
        {
            var code = string.IsNullOrEmpty(p.Barcode) ? p.Sku : p.Barcode;
            var label = new LabelRow(p.Name, code, Prefs.Symbol + p.SellingPrice.ToString("N2"), Barcode.Code128(code) ?? "", Barcode.Qr(code));
            return Enumerable.Repeat(label, copies);
        }).ToList();
        ViewBag.ProductId = productId;
        return View(rows);
    }
}
