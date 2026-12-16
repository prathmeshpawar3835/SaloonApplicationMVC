using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using QRCoder;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record TwoFactorSetup(bool Enabled, string? Key, string? QrSvg);

/// <summary>Password recovery and two-step sign-in.</summary>
public class SecurityController(UserManager<AppUser> users, SignInManager<AppUser> signIn, AppDbContext db, IMessageSender sender, IConfiguration config) : Controller
{
    [HttpGet]
    public IActionResult Forgot() => View(sender.IsConfigured(MessageChannel.Email));

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Forgot(string email)
    {
        var available = sender.IsConfigured(MessageChannel.Email);
        var user = available ? await users.FindByEmailAsync(email ?? "") : null;
        // The link address comes from configuration, never from the request's Host header.
        var baseUrl = config["App:PublicUrl"]?.TrimEnd('/');
        if (user is { IsActive: true } && baseUrl is not null)
        {
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GeneratePasswordResetTokenAsync(user)));
            await sender.SendAsync(MessageChannel.Email, user.Email!, "Reset your SalonMitra password",
                $"Open this link to choose a new password:\n{baseUrl}/Security/Reset?email={Uri.EscapeDataString(user.Email!)}&code={token}\n\nIf you did not ask for this, ignore this email.");
        }
        // Same answer whether or not the account exists.
        TempData[available && baseUrl is not null ? "Success" : "Error"] = available && baseUrl is not null
            ? "If that account exists, a reset link has been sent."
            : "Email is not set up on this server. Ask your salon owner or the platform administrator to reset your password.";
        return RedirectToAction(nameof(Forgot));
    }

    [HttpGet]
    public IActionResult Reset(string email, string code) => View((email, code));

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Reset(string email, string code, string password)
    {
        var user = await users.FindByEmailAsync(email ?? "");
        var result = IdentityResult.Failed(new IdentityError { Description = "The link is not valid or has expired." });
        if (user is not null)
        {
            try { result = await users.ResetPasswordAsync(user, Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code ?? "")), password ?? ""); }
            catch (FormatException) { }
        }
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View((email, code));
        }
        db.Audit("Password reset", email, user!.TenantId);
        await db.SaveChangesAsync();
        TempData["Success"] = "Password changed. Sign in with the new one.";
        return RedirectToAction("Login", "Account");
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> TwoFactor()
    {
        var user = (await users.GetUserAsync(User))!;
        if (user.TwoFactorEnabled) return View(new TwoFactorSetup(true, null, null));
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            await signIn.RefreshSignInAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
        }
        var uri = $"otpauth://totp/SalonMitra:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer=SalonMitra&digits=6";
        using var qr = new QRCodeGenerator().CreateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        return View(new TwoFactorSetup(false, key, new SvgQRCode(qr).GetGraphic(4)));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Enable(string code)
    {
        var user = (await users.GetUserAsync(User))!;
        if (!await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, (code ?? "").Replace(" ", "")))
        {
            TempData["Error"] = "That code is not correct.";
            return RedirectToAction(nameof(TwoFactor));
        }
        await users.SetTwoFactorEnabledAsync(user, true);
        var recovery = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8);
        await signIn.RefreshSignInAsync(user);
        db.Audit("Two-step sign-in enabled");
        await db.SaveChangesAsync();
        return View("Recovery", recovery!.ToList());
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Disable(string password)
    {
        var user = (await users.GetUserAsync(User))!;
        if (!await users.CheckPasswordAsync(user, password ?? ""))
        {
            TempData["Error"] = "The password is not correct.";
            return RedirectToAction(nameof(TwoFactor));
        }
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user);
        await signIn.RefreshSignInAsync(user);
        db.Audit("Two-step sign-in disabled");
        await db.SaveChangesAsync();
        TempData["Success"] = "Two-step sign-in is off.";
        return RedirectToAction(nameof(TwoFactor));
    }

    [HttpGet]
    public async Task<IActionResult> Code() => await signIn.GetTwoFactorAuthenticationUserAsync() is null ? RedirectToAction("Login", "Account") : View();

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Code(string code, bool recovery)
    {
        code = (code ?? "").Replace(" ", "");
        var result = recovery ? await signIn.TwoFactorRecoveryCodeSignInAsync(code)
            : await signIn.TwoFactorAuthenticatorSignInAsync(code, isPersistent: false, rememberClient: false);
        var user = await signIn.GetTwoFactorAuthenticationUserAsync() ?? await users.GetUserAsync(User);
        db.RecordSignIn(HttpContext, user, user?.Email ?? "", result.Succeeded ? "Signed in with code" : "Wrong code");
        await db.SaveChangesAsync();
        if (result.Succeeded) return RedirectToAction("Start", "Account");
        ModelState.AddModelError("", result.IsLockedOut ? "Too many attempts. Try again later." : "That code is not correct.");
        return View();
    }
}
