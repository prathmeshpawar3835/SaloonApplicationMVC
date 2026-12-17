using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Infrastructure.Services;

/// <summary>Sends queued messages and creates the daily reminders. Runs without a signed-in user.</summary>
public class MessageQueue(AppDbContext db, IMessageSender sender, SalonClock clock)
{
    public const int MaxAttempts = 3;

    public async Task<int> SendDueAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var due = await db.Messages.IgnoreQueryFilters().Where(m => m.Status == MessageStatus.Queued && m.NextAttemptUtc <= now)
            .OrderBy(m => m.Id).Take(50).ToListAsync(ct);
        foreach (var message in due)
        {
            var result = await sender.SendAsync(message.Channel, message.Recipient, message.Subject, message.Body, ct);
            message.Attempts++;
            message.Error = result.Error;
            message.Status = result.Sent ? MessageStatus.Sent : result.NotConfigured ? MessageStatus.NotConfigured
                : message.Attempts >= MaxAttempts ? MessageStatus.Failed : MessageStatus.Queued;
            message.NextAttemptUtc = now.AddMinutes(5 * message.Attempts);
            // Saved one by one so a crash does not resend what already went.
            await db.SaveChangesAsync(ct);
        }
        return due.Count;
    }

    /// <summary>Tells the owner about memberships that end within three days. Once for each membership.</summary>
    public async Task<int> NotifyMembershipsEndingAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var list = await db.Memberships.IgnoreQueryFilters().AsNoTracking().Include(m => m.Customer).Include(m => m.Plan)
            .Where(m => m.Status == MembershipStatus.Active && m.EndsOn >= today && m.EndsOn <= today.AddDays(3)).ToListAsync(ct);
        var added = 0;
        foreach (var m in list)
        {
            var title = $"Membership ending: {m.Customer?.FullName}, {m.Plan?.Name}, {m.EndsOn.ToString(Prefs.DayMonth)}";
            if (await db.Notifications.IgnoreQueryFilters().AnyAsync(n => n.TenantId == m.TenantId && n.Title == title, ct)) continue;
            db.ToOwners("Membership", title, $"/Customers/History/{m.CustomerId}", m.TenantId);
            added++;
        }
        await db.SaveChangesAsync(ct);
        return added;
    }

    /// <summary>Warns a salon owner a week and a day before the subscription ends.</summary>
    public async Task<int> QueueSubscriptionRemindersAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var dates = new[] { today.AddDays(7), today.AddDays(1) };
        var ending = await db.Subscriptions.AsNoTracking().Include(s => s.Plan).Where(s => s.EndsOn != null && dates.Contains(s.EndsOn.Value) && s.CancelledOn == null).ToListAsync(ct);
        var added = 0;
        foreach (var s in ending)
        {
            // A renewal already bought means there is nothing to remind about.
            if (await db.Subscriptions.AnyAsync(x => x.TenantId == s.TenantId && x.StartsOn > s.EndsOn, ct)) continue;
            var key = $"subscription:{s.Id}:{s.EndsOn:yyyyMMdd}:{s.EndsOn!.Value.DayNumber - today.DayNumber}";
            if (await db.Messages.IgnoreQueryFilters().AnyAsync(m => m.DedupeKey == key, ct)) continue;
            var owner = await db.Tenants.Where(t => t.Id == s.TenantId).Select(t => t.Email).SingleOrDefaultAsync(ct)
                ?? await db.Users.Where(u => u.TenantId == s.TenantId && u.BranchId == null).Select(u => u.Email).FirstOrDefaultAsync(ct);
            var text = $"Your {s.Plan!.Name} subscription ends on {s.EndsOn:dd MMM yyyy}. Renew to keep making changes.";
            db.Notifications.Add(new Notification { Kind = "Payment", TenantId = s.TenantId, Title = text, Url = "/Owner/Subscription" });
            db.Messages.Add(new OutboxMessage { TenantId = s.TenantId, Channel = MessageChannel.Email, Recipient = owner ?? "", Subject = "Subscription ending", Body = text, DedupeKey = key, NextAttemptUtc = clock.UtcNow });
            added++;
        }
        await db.SaveChangesAsync(ct);
        return added;
    }

    /// <summary>Once a day: birthday and anniversary greetings, birthday points, and points that have run out.</summary>
    public async Task<int> RunCustomerDayAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var done = 0;
        var salons = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active).ToListAsync(ct);
        foreach (var salon in salons)
        {
            var celebrating = await db.Customers.IgnoreQueryFilters().AsNoTracking().Where(c => c.TenantId == salon.Id
                && ((c.DateOfBirth != null && c.DateOfBirth.Value.Month == today.Month && c.DateOfBirth.Value.Day == today.Day)
                || (c.Anniversary != null && c.Anniversary.Value.Month == today.Month && c.Anniversary.Value.Day == today.Day))).ToListAsync(ct);
            foreach (var c in celebrating)
            {
                var birthday = c.DateOfBirth?.Month == today.Month && c.DateOfBirth?.Day == today.Day;
                var occasion = birthday ? "birthday" : "anniversary";
                var key = $"greet:{c.Id}:{occasion}:{today.Year}";
                if (await db.Messages.IgnoreQueryFilters().AnyAsync(m => m.DedupeKey == key, ct)
                    || await db.Notifications.IgnoreQueryFilters().AnyAsync(n => n.TenantId == salon.Id && n.Url == $"/Customers/History/{c.Id}?{key}", ct)) continue;
                db.Notifications.Add(new Notification { Kind = "Customer", TenantId = salon.Id, Title = $"{c.FullName} has a {occasion} today", Url = $"/Customers/History/{c.Id}?{key}" });
                if (salon.SendGreetings && c.MarketingOptIn)
                {
                    var channel = !c.NoWhatsApp && sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp
                        : !c.NoSms && sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms : (MessageChannel?)null;
                    if (channel is not null)
                        db.Messages.Add(new OutboxMessage { TenantId = salon.Id, Channel = channel.Value, Recipient = c.Mobile, DedupeKey = key, NextAttemptUtc = clock.UtcNow,
                            Body = $"Happy {occasion}, {c.FullName}! With warm wishes from {salon.Name}." });
                }
                if (birthday && salon.BirthdayPoints > 0)
                {
                    var reason = $"Birthday {today.Year}";
                    if (!await db.LoyaltyTransactions.IgnoreQueryFilters().AnyAsync(t => t.CustomerId == c.Id && t.Reason == reason, ct))
                        await db.PointsAsync(c.Id, salon.BirthdayPoints, reason);
                }
                done++;
                await db.SaveChangesAsync(ct);
            }

            if (salon.AutoWinBack) done += await QueueWinBackAsync(salon, ct);

            if (salon.PointExpiryMonths <= 0) continue;
            var cutoff = clock.UtcNow.AddMonths(-salon.PointExpiryMonths);
            var balances = await db.Customers.IgnoreQueryFilters().Where(c => c.TenantId == salon.Id && c.LoyaltyPoints > 0).Select(c => new { c.Id, c.LoyaltyPoints }).ToListAsync(ct);
            var history = await db.LoyaltyTransactions.IgnoreQueryFilters().Where(t => t.TenantId == salon.Id).GroupBy(t => t.CustomerId)
                .Select(g => new { g.Key, Old = g.Where(x => x.Points > 0 && x.CreatedDate < cutoff).Sum(x => x.Points), Used = -g.Where(x => x.Points < 0).Sum(x => x.Points) })
                .ToDictionaryAsync(x => x.Key, ct);
            foreach (var customer in balances)
            {
                // Points are used oldest first, so what remains of the old ones has expired.
                if (!history.TryGetValue(customer.Id, out var h)) continue;
                var expired = Math.Min(customer.LoyaltyPoints, h.Old - h.Used);
                if (expired <= 0) continue;
                await db.PointsAsync(customer.Id, -expired, "Expired");
                done++;
            }
            await db.SaveChangesAsync(ct);
        }
        return done;
    }

    /// <summary>One "we miss you" message per lapse, only to customers who opted in, on a channel that is set up and they allow. At most 50 a day per salon.</summary>
    private async Task<int> QueueWinBackAsync(Tenant salon, CancellationToken ct)
    {
        var queued = 0;
        var lapsed = await db.Customers.IgnoreQueryFilters().AsNoTracking().Where(c => c.TenantId == salon.Id && c.MarketingOptIn && !c.IsDeleted).ToDictionaryAsync(c => c.Id, ct);
        var candidates = (await LapsedForAsync(salon.Id, Math.Max(30, salon.WinBackDays), ct)).Where(x => lapsed.ContainsKey(x.CustomerId)).ToList();
        foreach (var (customerId, lastInvoice) in candidates)
        {
            if (queued >= 50) break;
            var c = lapsed[customerId];
            var key = $"winback:{c.Id}:{lastInvoice}";
            if (await db.Messages.IgnoreQueryFilters().AnyAsync(m => m.DedupeKey == key, ct)) continue;
            var channel = !c.NoWhatsApp && sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp
                : !c.NoSms && sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms : (MessageChannel?)null;
            if (channel is null) continue;
            db.Messages.Add(new OutboxMessage { TenantId = salon.Id, Channel = channel.Value, Recipient = c.Mobile, DedupeKey = key, NextAttemptUtc = clock.UtcNow,
                Body = $"Hi {c.FullName}, we miss you at {salon.Name}! It has been a while. Book your next visit{(string.IsNullOrWhiteSpace(salon.Phone) ? "" : $" or call {salon.Phone}")}." });
            queued++;
        }
        if (queued > 0) await db.SaveChangesAsync(ct);
        return queued;
    }

    private async Task<List<(int CustomerId, int LastInvoiceId)>> LapsedForAsync(int tenantId, int days, CancellationToken ct)
    {
        var from = clock.UtcNow.AddDays(-days);
        var to = clock.UtcNow.AddDays(-365);
        var rows = await db.Invoices.IgnoreQueryFilters().AsNoTracking().Where(i => i.TenantId == tenantId && i.Status == InvoiceStatus.Finalized && i.CustomerId != null)
            .GroupBy(i => i.CustomerId!.Value).Select(g => new { Id = g.Key, Last = g.Max(i => i.CreatedDate), LastInvoice = g.Max(i => i.Id) })
            .Where(x => x.Last < from && x.Last >= to).ToListAsync(ct);
        return rows.Select(x => (x.Id, x.LastInvoice)).ToList();
    }

    /// <summary>Tomorrow's appointments and memberships ending in a week, on whichever channel is set up.</summary>
    public async Task<int> QueueRemindersAsync(CancellationToken ct = default)
    {
        MessageChannel? channel = sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp
            : sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms : null;
        if (channel is null) return 0;
        var tomorrow = clock.Today.AddDays(1);
        var from = clock.ToUtc(tomorrow.ToDateTime(TimeOnly.MinValue));
        var to = from.AddDays(1);
        var salons = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.SendAppointmentReminders).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var queued = new List<OutboxMessage>();

        var appointments = await db.Appointments.IgnoreQueryFilters().AsNoTracking().Include(a => a.Customer)
            .Where(a => a.StartUtc >= from && a.StartUtc < to && (a.Status == AppointmentStatus.Confirmed || a.Status == AppointmentStatus.Pending)).ToListAsync(ct);
        foreach (var a in appointments.Where(a => salons.ContainsKey(a.TenantId) && !CustomerService.NoMobile(a.Customer!.Mobile)))
            queued.Add(Message(a.TenantId, $"appt:{a.Id}:{tomorrow:yyyyMMdd}", a.Customer!.Mobile,
                $"Reminder from {salons[a.TenantId]}: your appointment is tomorrow at {clock.ToLocal(a.StartUtc).ToString(Prefs.Time)}."));

        var ending = clock.Today.AddDays(7);
        var memberships = await db.Memberships.IgnoreQueryFilters().AsNoTracking().Include(m => m.Customer).Include(m => m.Plan)
            .Where(m => m.EndsOn == ending && m.Status == MembershipStatus.Active).ToListAsync(ct);
        foreach (var m in memberships.Where(m => salons.ContainsKey(m.TenantId) && !CustomerService.NoMobile(m.Customer!.Mobile)))
            queued.Add(Message(m.TenantId, $"member:{m.Id}", m.Customer!.Mobile,
                $"Your {m.Plan!.Name} membership at {salons[m.TenantId]} ends on {m.EndsOn.ToString(Prefs.DayMonth)}."));

        var keys = queued.Select(q => q.DedupeKey).ToList();
        var existing = await db.Messages.IgnoreQueryFilters().Where(x => keys.Contains(x.DedupeKey)).Select(x => x.DedupeKey).ToListAsync(ct);
        db.Messages.AddRange(queued.Where(q => !existing.Contains(q.DedupeKey)));
        await db.SaveChangesAsync(ct);
        return queued.Count - existing.Count;

        OutboxMessage Message(int tenantId, string key, string recipient, string body) =>
            new() { TenantId = tenantId, Channel = channel.Value, Recipient = recipient, Body = body, DedupeKey = key, NextAttemptUtc = clock.UtcNow };
    }
}
