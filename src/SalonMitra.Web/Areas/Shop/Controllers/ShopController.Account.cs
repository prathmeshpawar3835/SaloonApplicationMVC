using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Controllers;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Shop.Controllers;

public record CheckoutScreen(CartView Cart, Branch Branch, Customer Me, Guid RequestId, bool CanOrder);
public record GiftCardSummary(decimal Balance, DateOnly? ExpiresOn);

public partial class ShopController
{
    // ---- cart ----
    [HttpGet("cart")]
    public async Task<IActionResult> Cart()
    {
        if (_branch is null) return View(new CartView([], 0, 0, 0, []));
        var cart = await shop.CheckAsync(_branch.Id, ReadCart());
        // What the server found wrong is saved back, so the badge and the page agree.
        WriteCart(cart.Lines.Select(l => new CartRequest(l.ProductId, l.Quantity)));
        return View(cart);
    }

    [HttpPost("cart/add")]
    public async Task<IActionResult> Add(int productId, decimal quantity = 1, bool buyNow = false, string? returnUrl = null)
    {
        if (_branch is null) throw new BusinessException("Choose your branch first.");
        if (quantity is < 1 or > ShopService.MaxQuantity) throw new BusinessException($"Choose a quantity from 1 to {ShopService.MaxQuantity}.");
        var cart = ReadCart();
        var current = cart.FirstOrDefault(c => c.ProductId == productId)?.Quantity ?? 0;
        var wanted = new List<CartRequest>(cart.Where(c => c.ProductId != productId)) { new(productId, current + Math.Floor(quantity)) };
        var result = await shop.CheckAsync(_branch.Id, wanted, keepProblems: false);
        if (result.Lines.All(l => l.ProductId != productId)) throw new BusinessException("That product is not available at " + _branch.Name + " right now.");
        WriteCart(result.Lines.Select(l => new CartRequest(l.ProductId, l.Quantity)));
        TempData["Success"] = result.Removed.Count > 0 ? string.Join("; ", result.Removed) + "." : "Added to your cart.";
        return buyNow ? Redirect($"/shop/{_salon.Slug}/checkout") : Back(returnUrl, "/cart");
    }

    [HttpPost("cart/update")]
    public IActionResult Update(int productId, decimal quantity)
    {
        var cart = ReadCart().Where(c => c.ProductId != productId).ToList();
        if (quantity > 0) cart.Add(new CartRequest(productId, Math.Min(ShopService.MaxQuantity, Math.Floor(quantity))));
        WriteCart(cart);
        return Redirect($"/shop/{_salon.Slug}/cart");
    }

    [HttpPost("cart/clear")]
    public IActionResult Clear() { WriteCart([]); return Redirect($"/shop/{_salon.Slug}/cart"); }

    // ---- checkout ----
    [HttpGet("checkout")]
    public async Task<IActionResult> Checkout()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/checkout")}");
        if (_branch is null) return Redirect($"/shop/{_salon.Slug}/cart");
        var cart = await shop.CheckAsync(_branch.Id, ReadCart());
        if (cart.Lines.Count == 0) return Redirect($"/shop/{_salon.Slug}/cart");
        return View(new CheckoutScreen(cart, _branch, _me, Guid.NewGuid(), _canOrder));
    }

    [HttpPost("checkout"), EnableRateLimiting("login")]
    public async Task<IActionResult> Place(Guid requestId, string? notes)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        if (_branch is null) throw new BusinessException("Choose a branch for pickup.");
        if (!_canOrder) throw new BusinessException("This salon is not taking orders right now.");
        var order = await shop.PlaceAsync(_me.Id, _branch.Id, ReadCart(), notes, requestId);
        WriteCart([]);
        return Redirect($"/shop/{_salon.Slug}/order/{order.Id}?placed=true");
    }

    [HttpGet("order/{id:int}")]
    public async Task<IActionResult> Order(int id, bool placed = false)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/order/{id}")}");
        // Only the customer's own order is ever found.
        var order = await db.ShopOrders.AsNoTracking().Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == _me.Id);
        if (order is null) return NotFound();
        ViewBag.Placed = placed;
        ViewBag.BranchName = _branches.FirstOrDefault(b => b.Id == order.BranchId)?.Name ?? "the salon";
        ViewBag.Branch2 = _branches.FirstOrDefault(b => b.Id == order.BranchId);
        return View(order);
    }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/orders")}");
        return View(await db.ShopOrders.AsNoTracking().Include(o => o.Lines).Where(o => o.CustomerId == _me.Id).OrderByDescending(o => o.Id).Take(50).ToListAsync());
    }

    [HttpGet("order/{id:int}/invoice"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> OrderInvoice(int id, CancellationToken ct)
    {
        if (_me is null) return NotFound();
        var order = await db.ShopOrders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == _me.Id
            && o.Status == ShopOrderStatus.Completed && o.InvoiceId != null, ct);
        if (order is null) return NotFound();
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Lines).Include(i => i.Payments)
            .Include(i => i.Customer).Include(i => i.Branch)
            .SingleOrDefaultAsync(i => i.Id == order.InvoiceId && i.CustomerId == _me.Id && i.BranchId == order.BranchId, ct);
        return invoice is null ? NotFound() : File(InvoicePdf.Build(_salon, invoice,
            clock.ToLocal(invoice.CreatedDate).ToString(Prefs.DateTime), false), "application/pdf", invoice.Number.Replace('/', '-') + ".pdf");
    }

    [HttpPost("order/{id:int}/cancel")]
    public async Task<IActionResult> CancelOrder(int id)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        await shop.CancelByCustomerAsync(id, _me.Id);
        TempData["Success"] = "Your order was cancelled.";
        return Redirect($"/shop/{_salon.Slug}/order/{id}");
    }

    // ---- account ----
    private Task SignAsync(Customer c) => signIn.SignInAsync(HttpContext, c, HttpContext.RequestAborted);

    [HttpGet("login")]
    public IActionResult Login(string? returnUrl) { ViewBag.ReturnUrl = returnUrl; return View(); }

    [HttpPost("login"), EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string mobile, string password, string? returnUrl)
    {
        var customer = await portal.SignInAsync(mobile, password);
        if (customer is null) { TempData["Error"] = "The mobile number or password is not correct."; return Redirect($"/shop/{_salon.Slug}/login" + (returnUrl is null ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl))); }
        await SignAsync(customer);
        return Back(returnUrl, "");
    }

    [HttpPost("register"), EnableRateLimiting("login")]
    public async Task<IActionResult> Register(string name, string mobile, string password, bool marketing, string? returnUrl)
    {
        var customer = await portal.RegisterAsync(name, mobile, password);
        if (marketing) { (await db.Customers.SingleAsync(c => c.Id == customer.Id)).MarketingOptIn = true; await db.SaveChangesAsync(); }
        await SignAsync(customer);
        return Back(returnUrl, "");
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync(HttpContext, _me, HttpContext.RequestAborted);
        return Redirect($"/shop/{_salon.Slug}");
    }

    [HttpGet("account")]
    public async Task<IActionResult> Account()
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login?returnUrl={Uri.EscapeDataString($"/shop/{_salon.Slug}/account")}");
        ViewBag.PhotoImage = await db.ItemImages.AsNoTracking().Where(i => i.Kind == "profile" && i.ItemId == _me.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync();
        ViewBag.Wallet = _me.PortalVerified ? (decimal?)await StoredValueService.WalletBalanceAsync(db, _me.Id) : null;
        ViewBag.GiftCards = _me.PortalVerified ? await db.GiftCards.AsNoTracking()
            .Where(card => card.BoughtByCustomerId == _me.Id && !card.IsCancelled && card.Balance > 0
                && (card.ExpiresOn == null || card.ExpiresOn >= clock.Today))
            .OrderByDescending(card => card.Id).Select(card => new GiftCardSummary(card.Balance, card.ExpiresOn)).Take(20).ToListAsync() : [];
        return View(_me);
    }

    [HttpPost("account")]
    public async Task<IActionResult> Account(string name, string? email, bool marketing)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        name = (name ?? "").Trim();
        if (name.Length is < 2 or > 100) throw new BusinessException("Enter your name (2 to 100 characters).");
        if (!string.IsNullOrWhiteSpace(email) && (email.Length > 150 || !System.Net.Mail.MailAddress.TryCreate(email.Trim(), out _))) throw new BusinessException("That email address does not look right.");
        var me = await db.Customers.SingleAsync(c => c.Id == _me.Id);
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        (me.FullName, me.Email, me.MarketingOptIn) = (name, email, marketing);
        await db.SaveChangesAsync();
        TempData["Success"] = "Your details were saved.";
        return Redirect($"/shop/{_salon.Slug}/account");
    }

    [HttpPost("account/photo"), EnableRateLimiting("login")]
    public async Task<IActionResult> Photo(IFormFile photo, [FromServices] ImageService images, [FromServices] FileService files)
    {
        if (_me is null) return Redirect($"/shop/{_salon.Slug}/login");
        if (photo is null || photo.Length == 0) throw new BusinessException("Choose a picture.");
        if (await db.ItemImages.FirstOrDefaultAsync(i => i.Kind == "profile" && i.ItemId == _me.Id) is { } old) await images.DeleteAsync(old.Id);
        await using var stream = photo.OpenReadStream();
        await images.AddAsync("profile", _me.Id, photo.FileName, stream, .5m, .5m, 1m, null);
        TempData["Success"] = "Your picture was updated.";
        return Redirect($"/shop/{_salon.Slug}/account");
    }
}
