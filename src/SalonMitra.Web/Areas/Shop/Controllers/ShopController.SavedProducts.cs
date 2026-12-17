using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Shop.Controllers;

public record SavedProductsScreen(IReadOnlyList<ProductCard> Products, IReadOnlyList<int> Unavailable);

public partial class ShopController
{
    private string RecentProductCookie => $"sm_recent_{_salon.Id}";
    private IDataProtector RecentProductProtector => protection.CreateProtector("shop-recent-products", _salon.Id.ToString());

    private List<int> ReadRecentProducts()
    {
        if (Request.Cookies[RecentProductCookie] is not { Length: > 0 and < 1024 } cookie) return [];
        try
        {
            return RecentProductProtector.Unprotect(cookie).Split(',').Select(value => int.TryParse(value, out var id) ? id : 0)
                .Where(id => id > 0).Distinct().Take(6).ToList();
        }
        catch (CryptographicException) { return []; }
    }

    private void RememberProduct(int id)
    {
        var seen = ReadRecentProducts();
        if (seen.FirstOrDefault() == id) return;
        seen.Remove(id);
        seen.Insert(0, id);
        Response.Cookies.Append(RecentProductCookie, RecentProductProtector.Protect(string.Join(',', seen.Take(6))),
            new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, Path = $"/shop/{_salon.Slug}" });
    }

    [HttpPost("recent/clear")]
    public IActionResult ClearRecent()
    {
        Response.Cookies.Delete(RecentProductCookie, new CookieOptions { Path = $"/shop/{_salon.Slug}" });
        return Back(null, "");
    }

    private async Task<IReadOnlyList<ProductCard>> ProductCardsAsync(IReadOnlyList<int> ids)
    {
        if (_branch is null || ids.Count == 0) return [];
        var branchId = _branch.Id;
        var products = await shop.VisibleProducts(branchId).Where(product => ids.Contains(product.Id)).ToDictionaryAsync(p => p.Id);
        var images = await db.ItemImages.AsNoTracking().Where(image => image.Kind == "product" && ids.Contains(image.ItemId))
            .OrderBy(image => image.SortOrder).ThenBy(image => image.Id).ToListAsync();
        var stock = await shop.StockAsync(branchId, products.Keys);
        return ids.Where(products.ContainsKey).Select(id =>
            new ProductCard(products[id], images.FirstOrDefault(image => image.ItemId == id)?.Id, stock.GetValueOrDefault(id))).ToList();
    }

    [HttpGet("saved")]
    public async Task<IActionResult> Saved(CancellationToken ct)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/saved")}");
        var ids = await db.SavedProducts.AsNoTracking().Where(row => row.CustomerId == _me.Id)
            .OrderByDescending(row => row.Id).Select(row => row.ProductId).ToListAsync(ct);
        var products = await ProductCardsAsync(ids);
        return View(new SavedProductsScreen(products, ids.Except(products.Select(card => card.Product.Id)).ToList()));
    }

    [HttpPost("saved")]
    public async Task<IActionResult> SaveProduct(int productId, bool save, string? returnUrl, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var matching = db.SavedProducts.Where(row => row.CustomerId == _me.Id && row.ProductId == productId);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync($"saved-products:{_salon.Id}:{_me.Id}", ct);
        if (!await db.Customers.AnyAsync(c => c.Id == _me.Id, ct)) return Unauthorized();
        if (save)
        {
            if (_branch is null || !await shop.VisibleProducts(_branch.Id).AnyAsync(product => product.Id == productId, ct))
                return NotFound();
            if (!await matching.AnyAsync(ct))
            {
                if (await db.SavedProducts.CountAsync(row => row.CustomerId == _me.Id, ct) >= 100)
                    throw new BusinessException("Remove a saved product before adding another.");
                db.SavedProducts.Add(new SavedProduct { CustomerId = _me.Id, ProductId = productId });
                await db.SaveChangesAsync(ct);
            }
        }
        else await matching.ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return Back(returnUrl, "/saved");
    }
}
