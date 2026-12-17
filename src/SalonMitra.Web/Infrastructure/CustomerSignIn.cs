using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Controllers;

namespace SalonMitra.Web.Infrastructure;

public sealed class CustomerSignIn(AppDbContext db, SalonClock clock)
{
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);

    public async Task SignInAsync(HttpContext http, Customer customer, CancellationToken ct)
    {
        var stamp = PortalService.SessionStamp(customer) ?? throw new InvalidOperationException("Online access is not configured.");
        var now = clock.UtcNow;
        var session = new CustomerSession
        {
            TenantId = customer.TenantId, CustomerId = customer.Id, Key = Guid.NewGuid(), SecurityStamp = stamp,
            Device = DeviceName(http.Request.Headers.UserAgent.ToString()), SignedInUtc = now, ExpiresUtc = now.Add(SessionLifetime)
        };
        db.CustomerSessions.Add(session);
        await db.SaveChangesAsync(ct);
        var claims = new[]
        {
            new Claim("customer", customer.Id.ToString()), new Claim("salon", customer.TenantId.ToString()),
            new Claim("stamp", stamp), new Claim("device", session.Key.ToString("N"))
        };
        await http.SignInAsync(BookController.Scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, BookController.Scheme)),
            new AuthenticationProperties { ExpiresUtc = session.ExpiresUtc });
    }

    public async Task SignOutAsync(HttpContext http, Customer? customer, CancellationToken ct)
    {
        if (customer is not null && CustomerCookieEvents.SessionKey(http) is Guid key)
            await RevokeAsync(customer.Id, key, ct);
        await http.SignOutAsync(BookController.Scheme);
    }

    public Task<int> RevokeAsync(int customerId, Guid key, CancellationToken ct)
    {
        var now = clock.UtcNow;
        return db.CustomerSessions.Where(row => row.Key == key && row.CustomerId == customerId && row.RevokedUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.RevokedUtc, now), ct);
    }

    private static string DeviceName(string agent)
    {
        var browser = agent.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge"
            : agent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox"
            : agent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ? "Chrome"
            : agent.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari" : "Browser";
        var system = agent.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
            : agent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || agent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iOS"
            : agent.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
            : agent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ? "macOS"
            : agent.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux" : null;
        return system is null ? browser : $"{browser} · {system}";
    }
}
