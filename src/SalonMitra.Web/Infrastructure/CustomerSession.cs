using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Web.Controllers;

namespace SalonMitra.Web.Infrastructure;

internal static class CustomerSession
{
    public static async Task<Customer?> ReadAsync(HttpContext http, AppDbContext db, int tenantId)
    {
        var auth = await http.AuthenticateAsync(BookController.Scheme);
        if (!auth.Succeeded || auth.Principal.FindFirstValue("salon") != tenantId.ToString() ||
            !int.TryParse(auth.Principal.FindFirstValue("customer"), out var id)) return null;
        // Media requests do not have a salon slug. Bind both keys and exclude deleted customers explicitly.
        var customer = await db.Customers.AsNoTracking().IgnoreQueryFilters()
            .SingleOrDefaultAsync(c => c.Id == id && c.TenantId == tenantId && !c.IsDeleted, http.RequestAborted);
        if (customer is null) return null;
        var stamp = customer.PortalSecurityStamp?.ToString("N");
        // Existing password cookies remain valid until first stamp rotation.
        if (stamp is null && customer.PasswordHash is { Length: >= 16 } hash) stamp = hash[^16..];
        return stamp is not null && auth.Principal.FindFirstValue("stamp") == stamp ? customer : null;
    }

    public static Task SignInAsync(HttpContext http, Customer customer)
    {
        var stamp = customer.PortalSecurityStamp ?? throw new InvalidOperationException("Missing customer session stamp.");
        var identity = new ClaimsIdentity([new Claim("customer", customer.Id.ToString()),
            new Claim("salon", customer.TenantId.ToString()), new Claim("stamp", stamp.ToString("N"))], BookController.Scheme);
        return http.SignInAsync(BookController.Scheme, new ClaimsPrincipal(identity));
    }
}
