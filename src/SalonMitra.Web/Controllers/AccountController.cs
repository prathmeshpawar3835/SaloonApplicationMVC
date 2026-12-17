using SalonMitra.Domain.Entities;
using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Web.Controllers;

public class LoginModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public string Portal { get; set; } = Roles.Owner;
    public string? ReturnUrl { get; set; }
}

public class PasswordModel
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")] public string Current { get; set; } = "";
    [Required, DataType(DataType.Password), Display(Name = "New password")] public string New { get; set; } = "";
    [Required, DataType(DataType.Password), Compare(nameof(New)), Display(Name = "Repeat new password")] public string Confirm { get; set; } = "";
}

public class AccountController(SignInManager<AppUser> signIn, UserManager<AppUser> users, AppDbContext db, IMessageSender sender, IConfiguration config) : Controller
{
    public IActionResult Start()
    {
        if (User.IsInRole(Roles.SuperAdmin)) return RedirectToAction("Index", "Dashboard", new { area = "SuperAdmin" });
        if (User.IsInRole(Roles.Owner)) return RedirectToAction("Index", "Dashboard", new { area = "Owner" });
        if (User.IsInRole(Roles.Employee)) return RedirectToAction("Index", "Dashboard", new { area = "Employee" });
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Login(string? portal, string? returnUrl, bool blocked = false)
    {
        if (blocked) ModelState.AddModelError("", "This account is not active. Please contact support.");
        return View(new LoginModel { Portal = Roles.All.Contains(portal) ? portal! : Roles.Owner, ReturnUrl = returnUrl });
    }

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.FindByEmailAsync(model.Email);
        // The same message for every failure, so it does not reveal which accounts exist.
        var result = user is { IsActive: true } && await users.IsInRoleAsync(user, model.Portal)
            ? await signIn.PasswordSignInAsync(user, model.Password, isPersistent: false, lockoutOnFailure: true) : null;
        if (result?.RequiresTwoFactor == true) return RedirectToAction("Code", "Security");
        var ok = result?.Succeeded == true;
        db.RecordSignIn(HttpContext, user, model.Email, ok ? "Signed in" : result?.IsLockedOut == true ? "Locked out" : "Failed");
        db.Audit(ok ? "Login" : "Failed login", model.Email, user?.TenantId);
        await db.SaveChangesAsync();
        if (!ok)
        {
            ModelState.AddModelError("", "Sign in failed. Check the portal, email and password.");
            return View(model);
        }
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectToAction(nameof(Start));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        db.Audit("Logout");
        await db.SaveChangesAsync();
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet, Authorize]
    public IActionResult Password() => View(new PasswordModel());

    [HttpPost, Authorize]
    public async Task<IActionResult> Password(PasswordModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await users.ChangePasswordAsync(user, model.Current, model.New);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Password changed.";
        return RedirectToAction(nameof(Start));
    }

    /// <summary>The person's own recent sign-ins and email status.</summary>
    [HttpGet, Authorize]
    public async Task<IActionResult> Sessions()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        ViewBag.Verified = user.EmailConfirmed;
        ViewBag.CanSend = sender.IsConfigured(MessageChannel.Email) && config["App:PublicUrl"] is { Length: > 0 };
        return View(await db.Logins.AsNoTracking().Where(l => l.UserId == user.Id).OrderByDescending(l => l.Id).Take(30).ToListAsync());
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Preferences()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Challenge() : View((user.MutedKinds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Preferences(List<string> kinds)
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        // The boxes ticked are the kinds wanted; the rest are muted.
        user.MutedKinds = string.Join(',', NotificationKinds.All.Except(kinds));
        await users.UpdateAsync(user);
        TempData["Success"] = "Saved.";
        return RedirectToAction(nameof(Preferences));
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> SignOutEverywhere()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Challenge();
        // Every other cookie carries the old stamp and stops working within a minute.
        await users.UpdateSecurityStampAsync(user);
        await signIn.RefreshSignInAsync(user);
        db.Audit("Signed out other devices", user.Email);
        await db.SaveChangesAsync();
        TempData["Success"] = "Other devices will be signed out within a minute.";
        return RedirectToAction(nameof(Sessions));
    }

    [HttpPost, Authorize, EnableRateLimiting("login")]
    public async Task<IActionResult> SendVerification()
    {
        var user = await users.GetUserAsync(User);
        var baseUrl = config["App:PublicUrl"]?.TrimEnd('/');
        if (user is null) return Challenge();
        if (!sender.IsConfigured(MessageChannel.Email) || string.IsNullOrEmpty(baseUrl)) throw new BusinessException("Email is not set up on this server.");
        var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
        var result = await sender.SendAsync(MessageChannel.Email, user.Email!, "Confirm your email",
            $"Open this link to confirm your SalonMitra email address:\n{baseUrl}/Account/Confirm?id={user.Id}&code={token}");
        TempData[result.Sent ? "Success" : "Error"] = result.Sent ? "Confirmation link sent." : "The email could not be sent. Try again later.";
        return RedirectToAction(nameof(Sessions));
    }

    [HttpGet, EnableRateLimiting("login")]
    public async Task<IActionResult> Confirm(string? id, string? code)
    {
        var user = await users.FindByIdAsync(id ?? "");
        var ok = false;
        if (user is not null)
        {
            try { ok = (await users.ConfirmEmailAsync(user, Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code ?? "")))).Succeeded; }
            catch (FormatException) { }
        }
        return View("Message", ok ? ("Email confirmed", "Thank you. You can close this page.") : ("Link not valid", "Ask for a new confirmation link."));
    }

    public IActionResult Denied() => View("Message", ("Access denied", "Your account does not have permission to open this page."));
    public IActionResult NotInPlan(string feature) => View("Message", ("Not in your plan", $"{feature} is not included in the current subscription."));
    public IActionResult Expired() => View("Message", ("Subscription expired", "Records can still be viewed. Contact the platform administrator to renew."));
    /// <summary>A friendly page for a missing or forbidden address, instead of an empty response.</summary>
    [AllowAnonymous, IgnoreAntiforgeryToken, Route("Account/Status")]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code is 403 or 404 ? code : 404;
        return View("Message", code == 403 ? ("Not allowed", "You do not have access to this page.") : ("Page not found", "We could not find what you were looking for. Check the address or go back."));
    }

    public IActionResult Error() => View("Message", ("Something went wrong", "Please try again. If it keeps happening, contact support."));

    /// <summary>Staff with several branches pick the one they work in now. Only branches ticked for this person by the owner are accepted.</summary>
    [Microsoft.AspNetCore.Authorization.Authorize, HttpPost]
    public async Task<IActionResult> SwitchBranch(int branchId, string? returnUrl)
    {
        var user = await users.GetUserAsync(User) ?? throw new BusinessException("Please sign in again.");
        if (!await db.StaffBranches.AnyAsync(x => x.UserId == user.Id && x.BranchId == branchId && x.TenantId == user.TenantId)
            || !await db.Branches.IgnoreQueryFilters().AnyAsync(b => b.Id == branchId && b.TenantId == user.TenantId && b.IsActive))
            throw new BusinessException("You do not have access to that branch.");
        user.BranchId = branchId;
        OnboardingService.Ensure(await users.UpdateAsync(user));
        await signIn.RefreshSignInAsync(user);
        return returnUrl is not null && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : Redirect("/");
    }

}
