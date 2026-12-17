using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

public sealed class BackgroundSalonContext
{
    internal int? TenantId { get; set; }
}

public class HttpTenantContext(IHttpContextAccessor accessor, BackgroundSalonContext background) : ITenantContext
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;
    /// <summary>Set only by the public booking pages, from the salon named in the address.</summary>
    public const string PortalTenant = "portal_tenant";

    private int? Portal => accessor.HttpContext?.Items[PortalTenant] as int?;
    public int? TenantId => Portal ?? (int.TryParse(User?.FindFirstValue(ClaimNames.TenantId), out var id) ? (int?)id : null)
        ?? (accessor.HttpContext is null ? background.TenantId : null);
    public int? BranchId => Portal is null && int.TryParse(User?.FindFirstValue(ClaimNames.BranchId), out var id) ? id : null;
    public string? UserName => Portal is null ? User?.Identity?.Name : "online";
}

public class AppClaimsFactory(UserManager<AppUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.TenantId is int tenant) identity.AddClaim(new(ClaimNames.TenantId, tenant.ToString()));
        if (user.BranchId is int branch) identity.AddClaim(new(ClaimNames.BranchId, branch.ToString()));
        identity.AddClaim(new("full_name", user.FullName));
        return identity;
    }
}

public static class Policies
{
    public const string Appointments = "perm:" + Permissions.Appointments;
    public const string Billing = "perm:" + Permissions.Billing;
    public const string Customers = "perm:" + Permissions.Customers;

    public static void Add(AuthorizationOptions options)
    {
        foreach (var permission in Permissions.All)
            options.AddPolicy("perm:" + permission, p => p.RequireAssertion(c =>
                c.User.IsInRole(Roles.Owner) || (c.User.IsInRole(Roles.Employee) && c.User.HasClaim(Permissions.ClaimType, permission))));
    }
}

/// <summary>Marks a controller as part of a plan feature; checked by <see cref="TenantGateFilter"/>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireFeatureAttribute(string feature) : Attribute, IFilterMetadata
{
    public string Feature { get; } = feature;
}

/// <summary>Lets an expired salon still post here, for renewal.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWhenExpiredAttribute : Attribute, IFilterMetadata;

/// <summary>
/// Runs on every salon user's request: blocks suspended salons and disabled users, refuses features
/// outside the plan, and makes an expired subscription read only.
/// </summary>
public class TenantGateFilter(AppDbContext db, ITenantContext tenant, SubscriptionService subscriptions,
    SignInManager<AppUser> signIn, ITempDataDictionaryFactory tempData) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (context.Result is not null || tenant.TenantId is not int tenantId) return;
        // The public portals resolve their own salon, subscription and customer session.
        var route = context.ActionDescriptor.RouteValues;
        if (route["controller"] is "Account" or "Book" or "Payments" or "Receipt"
            || route["controller"] == "Shop" && route.TryGetValue("area", out var area) && area == "Shop") return;

        var userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var allowed = await db.Users.AnyAsync(u => u.Id == userId && u.IsActive && u.TenantId == tenantId)
            && await db.Tenants.AnyAsync(t => t.Id == tenantId && t.Status == TenantStatus.Active);
        if (!allowed)
        {
            await signIn.SignOutAsync();
            context.Result = new RedirectToActionResult("Login", "Account", new { area = "", blocked = true });
            return;
        }

        var status = await subscriptions.GetStatusAsync(tenantId);
        http.Items["subscription"] = status;
        var feature = context.Filters.OfType<RequireFeatureAttribute>().Select(filter => filter.Feature).FirstOrDefault(required => !status.Has(required));
        if (feature is not null)
        {
            context.Result = new RedirectToActionResult("NotInPlan", "Account", new { area = "", feature });
            return;
        }
        if (!HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method) && !status.AllowsChanges && !context.Filters.OfType<AllowWhenExpiredAttribute>().Any())
        {
            tempData.GetTempData(http)["Error"] = "The subscription has expired. Your data is safe and can be viewed; renew to make changes.";
            context.Result = new RedirectToActionResult("Expired", "Account", new { area = "" });
        }
    }
}

/// <summary>Turns a broken business rule into a message on the page the user came from.</summary>
public class BusinessExceptionFilter(ITempDataDictionaryFactory tempData) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var message = context.Exception switch
        {
            BusinessException e => e.Message,
            DbUpdateConcurrencyException => "Someone else changed this record. Please try again.",
            DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } } => "That value is already in use.",
            _ => null
        };
        if (message is null) return;
        // Pictures are sent by script; it needs the message itself, not a redirect to a page.
        if (context.HttpContext.Request.Headers["X-Requested-With"] == "fetch")
        {
            context.Result = new Microsoft.AspNetCore.Mvc.JsonResult(new { error = message }) { StatusCode = 400 };
            context.ExceptionHandled = true;
            return;
        }
        tempData.GetTempData(context.HttpContext)["Error"] = message;
        var referer = context.HttpContext.Request.Headers.Referer.ToString();
        context.Result = Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Authority == context.HttpContext.Request.Host.Value
            ? new LocalRedirectResult(uri.PathAndQuery) : new LocalRedirectResult("/");
        context.ExceptionHandled = true;
    }
}
