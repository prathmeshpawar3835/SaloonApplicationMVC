using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Infrastructure.Services;

public record RebookDue(int CustomerId, string Customer, string Mobile, bool OptedIn, int ServiceId, string Service, DateOnly LastVisit, int DaysSince, int EveryDays, string Basis);

/// <summary>
/// Finds customers who are due back. The interval comes from the service's own setting, or from how often this customer
/// has had that service before (their average gap, between two weeks and six months). Nobody with a booking already coming up,
/// or nudged in the last 30 days, is listed, and messages go only to customers who agreed to marketing.
/// </summary>
public class RebookService(AppDbContext db, SalonClock clock, IConfiguration config, IMessageSender sender)
{
    public const int CooldownDays = 30;
    private const int LookBackDays = 540;

    public async Task<IReadOnlyList<RebookDue>> DueAsync() => await DueCoreAsync(null);

    private async Task<List<RebookDue>> DueCoreAsync(int? tenantId)
    {
        var today = clock.Today;
        var since = clock.UtcNow.AddDays(-LookBackDays);
        IQueryable<Appointment> appointments = tenantId is null ? db.Appointments.AsNoTracking() : db.Appointments.IgnoreQueryFilters().AsNoTracking().Where(a => a.TenantId == tenantId);
        var visits = await appointments.Where(a => a.Status == AppointmentStatus.Completed && a.StartUtc >= since)
            .SelectMany(a => a.Items.Select(i => new { a.CustomerId, i.ServiceId, a.StartUtc })).ToListAsync();
        if (visits.Count == 0) return [];
        var now = clock.UtcNow;
        var booked = (await appointments.Where(a => a.StartUtc >= now && (a.Status == AppointmentStatus.Confirmed || a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.CheckedIn))
            .Select(a => a.CustomerId).Distinct().ToListAsync()).ToHashSet();
        IQueryable<RebookPrompt> prompts = tenantId is null ? db.RebookPrompts.AsNoTracking() : db.RebookPrompts.IgnoreQueryFilters().AsNoTracking().Where(p => p.TenantId == tenantId);
        var cool = clock.UtcNow.AddDays(-CooldownDays);
        var nudged = (await prompts.Where(p => p.CreatedDate >= cool).Select(p => p.CustomerId).Distinct().ToListAsync()).ToHashSet();
        IQueryable<SalonService> services = tenantId is null ? db.Services.AsNoTracking() : db.Services.IgnoreQueryFilters().AsNoTracking().Where(s => s.TenantId == tenantId && !s.IsDeleted);
        var catalogue = await services.Where(s => s.IsActive).ToDictionaryAsync(s => s.Id);
        IQueryable<Customer> customers = tenantId is null ? db.Customers.AsNoTracking() : db.Customers.IgnoreQueryFilters().AsNoTracking().Where(c => c.TenantId == tenantId);
        var people = await customers.ToDictionaryAsync(c => c.Id);

        var result = new List<RebookDue>();
        foreach (var group in visits.GroupBy(v => (v.CustomerId, v.ServiceId)))
        {
            var (customerId, serviceId) = group.Key;
            if (booked.Contains(customerId) || nudged.Contains(customerId) || !catalogue.TryGetValue(serviceId, out var service) || !people.TryGetValue(customerId, out var person)) continue;
            var days = group.Select(v => DateOnly.FromDateTime(clock.ToLocal(v.StartUtc))).Distinct().OrderBy(d => d).ToList();
            var last = days[^1];
            int every; string basis;
            if (service.RebookAfterDays is int fixedDays) { every = fixedDays; basis = "Service setting"; }
            else if (days.Count >= 2)
            {
                every = Math.Clamp((int)Math.Round(days.Zip(days.Skip(1), (a, b) => b.DayNumber - a.DayNumber).Average()), 14, 180);
                basis = "Usual gap";
            }
            else continue;
            var since2 = today.DayNumber - last.DayNumber;
            if (since2 < every) continue;
            result.Add(new(customerId, person.FullName, person.Mobile, person.MarketingOptIn, serviceId, service.Name, last, since2, every, basis));
        }
        // One line per customer: the service they are most overdue for.
        return result.GroupBy(r => r.CustomerId).Select(g => g.OrderByDescending(r => r.DaysSince - r.EveryDays).First()).OrderByDescending(r => r.DaysSince - r.EveryDays).ToList();
    }

    public MessageChannel? Channel => sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp : sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms : null;

    /// <summary>Puts the message in the outbox. Only for a customer who is due, agreed to marketing, and whom the salon can message.</summary>
    public async Task SendAsync(int customerId, int serviceId)
    {
        var due = (await DueAsync()).SingleOrDefault(d => d.CustomerId == customerId && d.ServiceId == serviceId) ?? throw new BusinessException("This customer is not due for a message now.");
        if (!due.OptedIn) throw new BusinessException("This customer has not agreed to marketing messages. Call them instead and mark them as contacted.");
        var channel = Channel ?? throw new BusinessException("WhatsApp or SMS is not set up, so nothing can be sent. Call the customer and mark them as contacted.");
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == db.CurrentTenantId);
        db.Messages.Add(Message(salon, channel, due));
        db.RebookPrompts.Add(new RebookPrompt { CustomerId = customerId, ServiceId = serviceId, How = "Message" });
        db.Audit("Rebook message", $"Customer {customerId}");
        await db.SaveChangesAsync();
    }

    public async Task MarkContactedAsync(int customerId, int serviceId)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId)) throw new BusinessException("Customer not found.");
        db.RebookPrompts.Add(new RebookPrompt { CustomerId = customerId, ServiceId = serviceId, How = "Manual" });
        await db.SaveChangesAsync();
    }

    /// <summary>Run by the hourly job for salons that switched it on: up to 30 messages per salon, and each customer at most once in 30 days.</summary>
    public async Task<int> QueueAutoAsync(CancellationToken ct = default)
    {
        var channel = Channel;
        if (channel is null) return 0;
        var salons = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.AutoRebookPrompts).ToListAsync(ct);
        var sent = 0;
        foreach (var salon in salons)
        {
            foreach (var due in (await DueCoreAsync(salon.Id)).Where(d => d.OptedIn).Take(30))
            {
                db.Messages.Add(Message(salon, channel.Value, due));
                db.RebookPrompts.Add(new RebookPrompt { TenantId = salon.Id, CustomerId = due.CustomerId, ServiceId = due.ServiceId, How = "Message" });
                sent++;
            }
            await db.SaveChangesAsync(ct);
        }
        return sent;
    }

    private OutboxMessage Message(Tenant salon, MessageChannel channel, RebookDue due)
    {
        var root = config["App:PublicUrl"]?.TrimEnd('/');
        var link = root is { Length: > 0 } ? $" Book here: {root}/book/{salon.Slug}" : "";
        return new OutboxMessage
        {
            TenantId = salon.Id, CustomerId = due.CustomerId, RequiresMarketingConsent = true, Channel = channel, Recipient = due.Mobile, NextAttemptUtc = clock.UtcNow,
            DedupeKey = $"rebook:{due.CustomerId}:{clock.Today:yyyyMMdd}",
            Body = $"Hi {due.Customer.Split(' ')[0]}, it has been {due.DaysSince} days since your {due.Service} at {salon.Name}. Time for another?{link}"
        };
    }
}
