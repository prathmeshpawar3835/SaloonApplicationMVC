using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record AccountPrivacyScreen(Customer Customer, IReadOnlyList<CustomerSession> Sessions, Guid? CurrentDevice);

public partial class BookController
{
    [HttpGet("account"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> AccountPrivacy([FromServices] IMessageSender sender, [FromServices] IConfiguration config,
        [FromServices] SalonAiService ai, [FromServices] AiWhatsAppAssistant whatsapp, CancellationToken ct)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl = Request.Path.Value });
        ViewBag.CanVerifyEmail = sender.IsConfigured(MessageChannel.Email) && EmailVerificationRoot(config) is not null;
        ViewBag.CanUseAiWhatsApp = _me.PortalVerified && !_me.NoWhatsApp && whatsapp.Configured
            && await ai.IsAvailableAsync(SalonAiFeature.WhatsAppBooking);
        var now = clock.UtcNow;
        var stamp = PortalService.SessionStamp(_me);
        var devices = await db.CustomerSessions.AsNoTracking().Where(session => session.CustomerId == _me.Id
            && session.SecurityStamp == stamp && session.RevokedUtc == null && session.ExpiresUtc > now)
            .OrderByDescending(session => session.SignedInUtc).ToListAsync(ct);
        return View(new AccountPrivacyScreen(_me, devices, CustomerCookieEvents.SessionKey(HttpContext)));
    }

    [HttpPost("account/whatsapp-ai")]
    public async Task<IActionResult> SaveAiWhatsAppConsent(bool consent, [FromServices] SalonAiService ai,
        [FromServices] AiWhatsAppAssistant whatsapp, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest();
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.Id == _me.Id, ct);
        if (customer is null) return Unauthorized();
        if (consent && (!customer.PortalVerified || customer.NoWhatsApp || customer.DeletionRequestedUtc is not null || !whatsapp.Configured
            || !await ai.IsAvailableAsync(SalonAiFeature.WhatsAppBooking))) return Forbid();
        customer.AiWhatsAppOptIn = consent;
        await db.SaveChangesAsync(ct);
        return Back(nameof(AccountPrivacy));
    }

    [HttpPost("account/device/revoke")]
    public async Task<IActionResult> RevokeDevice(Guid key, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        if (await signIn.RevokeAsync(_me.Id, key, ct) == 0) return NotFound();
        if (key == CustomerCookieEvents.SessionKey(HttpContext))
        {
            await HttpContext.SignOutAsync(Scheme);
            return Back(nameof(Login));
        }
        TempData["Success"] = "Device signed out.";
        return Back(nameof(AccountPrivacy));
    }

    private static string? EmailVerificationRoot(IConfiguration config) =>
        !string.Equals(config["Messaging:Mode"], "Dummy", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(config["App:PublicUrl"], UriKind.Absolute, out var root) && root.Scheme == Uri.UriSchemeHttps
        && string.IsNullOrEmpty(root.UserInfo) && string.IsNullOrEmpty(root.Query) && string.IsNullOrEmpty(root.Fragment)
            ? root.AbsoluteUri.TrimEnd('/') : null;

    private ITimeLimitedDataProtector EmailVerificationToken(IDataProtectionProvider protection) =>
        protection.CreateProtector("SalonMitra.EmailVerification", _salon.Id.ToString(), _me!.Id.ToString(),
            PortalService.SessionStamp(_me)!).ToTimeLimitedDataProtector();

    [HttpPost("account/email/send"), EnableRateLimiting("login")]
    public async Task<IActionResult> SendEmailVerification([FromServices] IMessageSender sender, [FromServices] IConfiguration config,
        [FromServices] IDataProtectionProvider protection, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var root = EmailVerificationRoot(config);
        var email = _me.Email;
        if (root is null || !sender.IsConfigured(MessageChannel.Email) || string.IsNullOrWhiteSpace(email))
            throw new BusinessException("Email verification is unavailable for this account.");
        if (email == _me.VerifiedEmail) return Back(nameof(AccountPrivacy));
        var now = clock.UtcNow;
        var eligible = now.AddMinutes(-1);
        var reserved = await db.Customers.Where(c => c.Id == _me.Id && c.Email == email
                && (c.EmailVerificationSentUtc == null || c.EmailVerificationSentUtc <= eligible))
            .ExecuteUpdateAsync(update => update.SetProperty(c => c.EmailVerificationSentUtc, now), ct);
        if (reserved == 0) throw new BusinessException("Wait a minute before requesting another verification email.");
        var token = EmailVerificationToken(protection).Protect(email, TimeSpan.FromMinutes(30));
        var link = $"{root}/book/{Uri.EscapeDataString(_salon.Slug)}/account/email/verify?token={Uri.EscapeDataString(token)}";
        var delivery = await sender.SendAsync(MessageChannel.Email, email, "Verify your SalonMitra email",
            $"Open this link to verify your email for {_salon.Name}. It expires in 30 minutes.\n\n{link}", ct);
        if (!delivery.Sent) throw new BusinessException("The verification email could not be sent. Try again in a minute.");
        TempData["Success"] = "Verification email sent.";
        return Back(nameof(AccountPrivacy));
    }

    [HttpGet("account/email/verify"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult VerifyEmail(string? token)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl = Request.Path + Request.QueryString });
        return View((object?)token);
    }

    [HttpPost("account/email/verify"), EnableRateLimiting("login")]
    public async Task<IActionResult> ConfirmEmailVerification(string? token, [FromServices] IDataProtectionProvider protection, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        string? email = null;
        if (token is { Length: > 0 and <= 2048 })
        {
            try { email = EmailVerificationToken(protection).Unprotect(token); }
            catch (CryptographicException) { }
        }
        if (email is null || email != _me.Email) throw new BusinessException("The email link is invalid or has expired.");
        var customer = await db.Customers.SingleAsync(c => c.Id == _me.Id && c.Email == email, ct);
        customer.VerifiedEmail = email;
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Email verified.";
        return Back(nameof(AccountPrivacy));
    }

    [HttpPost("account/logout-all")]
    public async Task<IActionResult> LogoutAll(CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var customer = await db.Customers.SingleAsync(c => c.Id == _me.Id, ct);
        customer.PortalSessionStamp = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
        await HttpContext.SignOutAsync(Scheme);
        TempData["Success"] = "Signed out of SalonMitra on all devices.";
        return Back(nameof(Login));
    }

    [HttpPost("account/deletion-request")]
    public async Task<IActionResult> RequestDeletion(CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var customer = await db.Customers.SingleAsync(c => c.Id == _me.Id, ct);
        if (customer.DeletionRequestedUtc is null)
        {
            customer.DeletionRequestedUtc = clock.UtcNow;
            db.ToOwners("Customer", "A customer requested account deletion.", $"/Customers/History/{customer.Id}", _salon.Id);
            db.Audit("Customer account deletion requested", $"Customer {customer.Id}", _salon.Id);
            await db.SaveChangesAsync(ct);
        }
        TempData["Success"] = "Your deletion request was sent to the salon.";
        return Back(nameof(AccountPrivacy));
    }

    [HttpPost("account/preferences")]
    public async Task<IActionResult> SaveContactPreferences(bool marketing, bool sms, bool whatsapp, bool email, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var customer = await db.Customers.SingleAsync(c => c.Id == _me.Id, ct);
        (customer.MarketingOptIn, customer.NoSms, customer.NoWhatsApp, customer.NoEmail) = (marketing, !sms, !whatsapp, !email);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Notification preferences saved.";
        return Back(nameof(AccountPrivacy));
    }

    [HttpPost("account/export"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ExportAccount(CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        var bookings = await Visible().AsNoTracking().OrderBy(a => a.StartUtc).Select(a => new
        {
            a.StartUtc, a.EndUtc, a.Status, Branch = a.Branch!.Name,
            Services = a.Items.Select(item => item.Service!.Name).ToList()
        }).ToListAsync(ct);
        var orders = await db.ShopOrders.AsNoTracking().Where(o => o.CustomerId == _me.Id).OrderBy(o => o.Id).Select(o => new
        {
            o.Number, o.CreatedDate, o.Status, o.Total, Items = o.Lines.Select(line => new { line.Name, line.Quantity, line.Total }).ToList()
        }).ToListAsync(ct);
        var invoices = _me.PortalVerified
            ? await db.Invoices.AsNoTracking().Where(i => i.CustomerId == _me.Id).OrderBy(i => i.Id)
                .Select(i => new { i.Number, i.CreatedDate, i.Total, i.Paid, i.Credited, i.Status }).ToListAsync(ct)
            : [];
        var memberships = _me.PortalVerified
            ? await db.Memberships.AsNoTracking().Where(m => m.CustomerId == _me.Id).OrderBy(m => m.Id)
                .Select(m => new { Plan = m.Plan!.Name, m.StartsOn, m.EndsOn, m.SessionsLeft, m.Status }).ToListAsync(ct)
            : [];
        var savedProducts = await db.SavedProducts.AsNoTracking().Where(row => row.CustomerId == _me.Id)
            .Join(db.Products, row => row.ProductId, product => product.Id, (row, product) => new { product.Name, SavedUtc = row.CreatedDate })
            .ToListAsync(ct);
        var savedStylists = await db.SavedStylists.AsNoTracking().Where(row => row.CustomerId == _me.Id)
            .Select(row => new { row.EmployeeId, SavedUtc = row.CreatedDate }).ToListAsync(ct);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Salon = _salon.Name,
            Profile = new { _me.FullName, _me.Email, _me.Mobile, _me.MarketingOptIn, _me.NoEmail, _me.NoSms, _me.NoWhatsApp, _me.AiWhatsAppOptIn, _me.DeletionRequestedUtc },
            Bookings = bookings, Orders = orders, Invoices = invoices, Memberships = memberships, SavedProducts = savedProducts, SavedStylists = savedStylists
        }, new JsonSerializerOptions { WriteIndented = true, Converters = { new JsonStringEnumConverter() } });
        return File(bytes, "application/json", "salonmitra-account.json");
    }
}
