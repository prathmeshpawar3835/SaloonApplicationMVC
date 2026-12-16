using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Web.Infrastructure;

/// <summary>Live updates. A connection joins only the groups of the salon in its own sign-in.</summary>
[Authorize]
public class LiveHub : Hub
{
    public static string Staff(int tenantId) => $"salon-{tenantId}";
    public static string Owners(int tenantId) => $"owners-{tenantId}";

    public override async Task OnConnectedAsync()
    {
        if (Context.UserIdentifier is { } uid) await Groups.AddToGroupAsync(Context.ConnectionId, "user-" + uid);
        if (Context.User?.IsInRole(Roles.SuperAdmin) == true) await Groups.AddToGroupAsync(Context.ConnectionId, "platform");
        if (int.TryParse(Context.User?.FindFirst(ClaimNames.TenantId)?.Value, out var tenantId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Staff(tenantId));
            if (Context.User!.IsInRole(Roles.Owner)) await Groups.AddToGroupAsync(Context.ConnectionId, Owners(tenantId));
        }
        await base.OnConnectedAsync();
    }
}

/// <summary>Tells open screens about new notifications and calendar changes once they are saved.</summary>
public class LivePush(IHubContext<LiveHub> hub, ILogger<LivePush> log) : SaveChangesInterceptor
{
    private sealed record Pending(List<(string Group, string Title)> Notes, HashSet<int> Calendars);
    private readonly ConditionalWeakTable<DbContext, Pending> _pending = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (data.Context is { } context)
        {
            var entries = context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList();
            var pending = new Pending(
                entries.Where(e => e.State == EntityState.Added).SelectMany(e => e.Entity switch
                {
                    Notification { Audience: "Staff" } n => new[] { ("user-" + n.UserId, n.Title) },
                    Notification n => new[] { (LiveHub.Owners(n.TenantId), n.Title) },
                    PlatformAlert p => new[] { ("platform", p.Title) },
                    _ => Array.Empty<(string, string)>()
                }).ToList(),
                entries.Where(e => e.Entity is Appointment).Select(e => ((Appointment)e.Entity).TenantId).ToHashSet());
            _pending.AddOrUpdate(context, pending);
        }
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken ct = default)
    {
        if (data.Context is { } context && _pending.TryGetValue(context, out var pending))
        {
            _pending.Remove(context);
            try
            {
                foreach (var (group, title) in pending.Notes) await hub.Clients.Group(group).SendAsync("notify", title, CancellationToken.None);
                foreach (var tenant in pending.Calendars) await hub.Clients.Group(LiveHub.Staff(tenant)).SendAsync("appointments", CancellationToken.None);
            }
            // The data is saved; a missed live update is only cosmetic.
            catch (Exception ex) { log.LogWarning(ex, "Live update not sent"); }
        }
        return result;
    }
}
