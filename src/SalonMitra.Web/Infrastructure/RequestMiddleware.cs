using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using Serilog.Context;

namespace SalonMitra.Web.Infrastructure;

/// <summary>Gives every request an id that appears in its log lines and response.</summary>
public class CorrelationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var sent = context.Request.Headers["X-Correlation-ID"].ToString();
        // A caller's id is kept only when it is harmless to put in a log.
        var id = sent.Length is > 0 and <= 64 && sent.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? sent : context.TraceIdentifier;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Correlation-ID"] = id;
            return Task.CompletedTask;
        });
        using (LogContext.PushProperty("CorrelationId", id)) await next(context);
    }
}

/// <summary>Loads the salon's time zone, currency, language and formats before anything is rendered.</summary>
public class PreferencesMiddleware(RequestDelegate next)
{
    public static string CacheKey(int tenantId) => $"prefs:{tenantId}";

    public async Task InvokeAsync(HttpContext context, AppDbContext db, IMemoryCache cache)
    {
        var cancellationToken = context.RequestAborted;
        int? tenantId = int.TryParse(context.User.FindFirstValue(ClaimNames.TenantId), out var claim) ? claim : null;
        // The public booking page and a salon's own login link are branded from the address.
        var path = context.Request.Path.Value ?? "";
        var isCustomerSite = path.StartsWith("/book/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/shop/", StringComparison.OrdinalIgnoreCase);
        var slug = isCustomerSite ? path.Split('/', StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1)
            : HttpMethods.IsGet(context.Request.Method) && path.Equals("/Account/Login", StringComparison.OrdinalIgnoreCase) ? context.Request.Query["salon"].ToString() : null;
        if (!string.IsNullOrEmpty(slug))
        {
            var found = await db.Tenants.AsNoTracking().Where(t => t.Slug == slug).Select(t => (int?)t.Id).SingleOrDefaultAsync(cancellationToken);
            if (found is int id)
            {
                tenantId = id;
                if (!isCustomerSite) context.Items[HttpTenantContext.PortalTenant] = id;
            }
        }
        if (tenantId is int tenant)
        {
            Prefs.Set = await cache.GetOrCreateAsync(CacheKey(tenant), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
                return await db.Tenants.AsNoTracking().Where(t => t.Id == tenant)
                    .Select(t => new SalonPrefs(t.TimeZoneId, t.Currency, t.Language, t.DateFormat, t.TimeFormat)).SingleOrDefaultAsync(cancellationToken);
            });
        }
        // A language chosen on this browser wins over the salon's default.
        if (context.Request.Cookies[Localizer.Cookie] is { } chosen && Localizer.Codes.Contains(chosen)) Prefs.Set = Prefs.Current with { Language = chosen };
        await next(context);
    }
}
