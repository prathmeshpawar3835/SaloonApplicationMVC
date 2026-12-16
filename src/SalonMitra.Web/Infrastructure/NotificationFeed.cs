using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Web.Infrastructure;

public record FeedItem(string Title, string? Url, string Kind, DateTime CreatedDate, bool Read);

/// <summary>What each kind of person sees in their bell: owners the salon's, staff their own, the platform team its alerts.</summary>
public static class NotificationFeed
{
    private static async Task<(string? Uid, List<string> Muted)> WhoAsync(AppDbContext db, ClaimsPrincipal user)
    {
        var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var muted = await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.MutedKinds).SingleOrDefaultAsync();
        return (uid, (muted ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList());
    }

    public static async Task<int> UnreadAsync(this AppDbContext db, ClaimsPrincipal user)
    {
        var (uid, muted) = await WhoAsync(db, user);
        if (user.IsInRole(Roles.SuperAdmin)) return await db.PlatformAlerts.CountAsync(n => n.ReadUtc == null && !muted.Contains(n.Kind));
        if (user.IsInRole(Roles.Owner)) return await db.Notifications.CountAsync(n => n.Audience == "Owner" && n.ReadUtc == null && !muted.Contains(n.Kind));
        return await db.Notifications.CountAsync(n => n.Audience == "Staff" && n.UserId == uid && n.ReadUtc == null && !muted.Contains(n.Kind));
    }

    public static async Task<List<FeedItem>> LatestAsync(this AppDbContext db, ClaimsPrincipal user)
    {
        var (uid, muted) = await WhoAsync(db, user);
        if (user.IsInRole(Roles.SuperAdmin))
            return (await db.PlatformAlerts.AsNoTracking().Where(n => !muted.Contains(n.Kind)).OrderByDescending(n => n.Id).Take(100).ToListAsync())
                .Select(n => new FeedItem(n.Title, n.Url, n.Kind, n.CreatedDate, n.ReadUtc != null)).ToList();
        var mine = user.IsInRole(Roles.Owner) ? db.Notifications.Where(n => n.Audience == "Owner") : db.Notifications.Where(n => n.Audience == "Staff" && n.UserId == uid);
        return (await mine.AsNoTracking().Where(n => !muted.Contains(n.Kind)).OrderByDescending(n => n.Id).Take(100).ToListAsync())
            .Select(n => new FeedItem(n.Title, n.Url, n.Kind, n.CreatedDate, n.ReadUtc != null)).ToList();
    }

    public static async Task MarkAllReadAsync(this AppDbContext db, ClaimsPrincipal user)
    {
        var uid = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var now = DateTime.UtcNow;
        if (user.IsInRole(Roles.SuperAdmin)) await db.PlatformAlerts.Where(n => n.ReadUtc == null).ExecuteUpdateAsync(u => u.SetProperty(n => n.ReadUtc, now));
        else if (user.IsInRole(Roles.Owner)) await db.Notifications.Where(n => n.Audience == "Owner" && n.ReadUtc == null).ExecuteUpdateAsync(u => u.SetProperty(n => n.ReadUtc, now));
        else await db.Notifications.Where(n => n.Audience == "Staff" && n.UserId == uid && n.ReadUtc == null).ExecuteUpdateAsync(u => u.SetProperty(n => n.ReadUtc, now));
    }
}
