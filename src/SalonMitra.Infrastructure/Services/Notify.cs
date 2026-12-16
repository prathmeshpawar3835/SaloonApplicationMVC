using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Adds notifications; they are saved with the caller's next SaveChanges.</summary>
public static class Notify
{
    public static void ToOwners(this AppDbContext db, string kind, string title, string? url, int? tenantId = null)
    {
        var note = new Notification { Kind = kind, Title = title, Url = url };
        if (tenantId is int id) note.TenantId = id;
        db.Notifications.Add(note);
    }

    /// <summary>Goes to the sign-in of that staff member, if they have one.</summary>
    public static async Task ToStaffAsync(this AppDbContext db, int employeeId, string kind, string title, string? url)
    {
        var user = await db.Employees.Where(e => e.Id == employeeId).Select(e => e.UserId).SingleOrDefaultAsync();
        if (user is not null) db.Notifications.Add(new Notification { Audience = "Staff", UserId = user, Kind = kind, Title = title, Url = url });
    }

    public static void ToPlatform(this AppDbContext db, string kind, string title, string? url) =>
        db.PlatformAlerts.Add(new PlatformAlert { Kind = kind, Title = title, Url = url });
}
