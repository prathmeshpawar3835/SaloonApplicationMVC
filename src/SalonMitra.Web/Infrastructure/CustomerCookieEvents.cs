using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

public sealed class CustomerCookieEvents(AppDbContext db, SalonClock clock) : CookieAuthenticationEvents
{
    internal static readonly object CustomerItem = new();
    private static readonly object SessionItem = new();

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (int.TryParse(principal?.FindFirstValue("salon"), out var tenantId)
            && int.TryParse(principal?.FindFirstValue("customer"), out var customerId))
        {
            var customer = await db.Customers.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(c => c.TenantId == tenantId && c.Id == customerId && !c.IsDeleted, context.HttpContext.RequestAborted);
            if (customer is not null && PortalService.SessionStamp(customer) is { } stamp && stamp == principal!.FindFirstValue("stamp"))
            {
                if (principal.FindFirstValue("device") is { } device)
                {
                    var now = clock.UtcNow;
                    if (!Guid.TryParseExact(device, "N", out var key) || !await db.CustomerSessions.IgnoreQueryFilters()
                        .AnyAsync(s => s.Key == key && s.TenantId == tenantId && s.CustomerId == customerId && s.SecurityStamp == stamp
                            && s.RevokedUtc == null && s.ExpiresUtc > now, context.HttpContext.RequestAborted))
                    {
                        context.RejectPrincipal();
                        return;
                    }
                    context.HttpContext.Items[SessionItem] = key;
                }
                context.HttpContext.Items[CustomerItem] = customer;
                context.HttpContext.Response.Headers.CacheControl = "private,no-store";
                return;
            }
        }
        context.RejectPrincipal();
    }

    internal static Customer? ForTenant(HttpContext http, int tenantId) =>
        http.Items[CustomerItem] is Customer customer && customer.TenantId == tenantId ? customer : null;

    internal static Guid? SessionKey(HttpContext http) => http.Items[SessionItem] as Guid?;
}
