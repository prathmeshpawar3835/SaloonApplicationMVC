using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record MarketingScreen(IReadOnlyList<OutboxMessage> History, IReadOnlyDictionary<MessageChannel, bool> Ready,
    IReadOnlyList<MessageTemplate> Templates, IReadOnlyList<string> Tags, IReadOnlyList<string> Groups, bool SendGreetings,
    IReadOnlyDictionary<string, int> Segments, bool AutoWinBack, int WinBackDays);

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Marketing)]
public class MarketingController(AppDbContext db, IMessageSender sender, SalonClock clock, CrmService crm) : OwnerController
{
    public async Task<IActionResult> Index()
    {
        var labels = await db.Customers.AsNoTracking().Where(c => c.Tags != null || c.GroupName != null).Select(c => new { c.Tags, c.GroupName }).ToListAsync();
        return View(new MarketingScreen(
            await db.Messages.AsNoTracking().OrderByDescending(m => m.Id).Take(200).ToListAsync(),
            Enum.GetValues<MessageChannel>().ToDictionary(c => c, sender.IsConfigured),
            await db.Templates.AsNoTracking().OrderBy(t => t.Name).ToListAsync(),
            labels.SelectMany(l => (l.Tags ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList(),
            labels.Where(l => l.GroupName != null).Select(l => l.GroupName!).Distinct().Order().ToList(),
            await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.SendGreetings).SingleAsync(),
            await crm.CountsAsync(),
            await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.AutoWinBack).SingleAsync(),
            await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.WinBackDays).SingleAsync()));
    }

    /// <summary>Only customers who agreed to marketing, and not on a channel they refused, are ever included.</summary>
    [HttpPost]
    public async Task<IActionResult> Send(string segment, MessageChannel channel, string? message, int? templateId, DateTime? sendAt)
    {
        if (string.IsNullOrWhiteSpace(message) && templateId is int t) message = await db.Templates.Where(x => x.Id == t).Select(x => x.Body).SingleOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(message) || message.Length > 600) throw new BusinessException("Write a message of up to 600 characters.");
        if (!sender.IsConfigured(channel)) throw new BusinessException($"{channel} is not set up, so nothing can be sent.");
        if (sendAt is DateTime at && (at < clock.Now.AddMinutes(-5) || at > clock.Now.AddMonths(6))) throw new BusinessException("Choose a time within the next six months.");
        var due = sendAt is DateTime when ? clock.ToUtc(when) : clock.UtcNow;
        var today = clock.Today;
        var customers = await db.Customers.AsNoTracking().Where(c => c.MarketingOptIn).ToListAsync();
        if (segment == "birthday") customers = customers.Where(c => c.DateOfBirth?.Month == today.Month).ToList();
        else if (segment == "anniversary") customers = customers.Where(c => c.Anniversary?.Month == today.Month).ToList();
        else if (segment == "inactive")
        {
            var since = clock.UtcNow.AddDays(-60);
            var recent = (await db.Invoices.Where(i => i.CreatedDate >= since && i.CustomerId != null).Select(i => i.CustomerId!.Value).ToListAsync()).ToHashSet();
            customers = customers.Where(c => !recent.Contains(c.Id)).ToList();
        }
        else if (segment == "members")
        {
            var members = (await db.Memberships.Where(m => m.Status == MembershipStatus.Active && m.EndsOn >= today).Select(m => m.CustomerId).ToListAsync()).ToHashSet();
            customers = customers.Where(c => members.Contains(c.Id)).ToList();
        }
        else if (CrmService.Segments.Any(x => x.Code == segment))
        {
            var ids = await crm.IdsAsync(segment);
            customers = customers.Where(c => ids.Contains(c.Id)).ToList();
        }
        else if (segment.StartsWith("tag:"))
            customers = customers.Where(c => (c.Tags ?? "").Split(',', StringSplitOptions.TrimEntries).Contains(segment[4..], StringComparer.OrdinalIgnoreCase)).ToList();
        else if (segment.StartsWith("group:")) customers = customers.Where(c => c.GroupName == segment[6..]).ToList();
        else if (segment != "all") throw new BusinessException("Choose who to send to.");

        customers = channel switch
        {
            MessageChannel.Email => customers.Where(c => !c.NoEmail && !string.IsNullOrEmpty(c.Email)).ToList(),
            MessageChannel.Sms => customers.Where(c => !c.NoSms).ToList(),
            _ => customers.Where(c => !c.NoWhatsApp).ToList()
        };
        var salon = await db.Tenants.AsNoTracking().Where(x => x.Id == TenantId).Select(x => x.Name).SingleAsync();
        db.Messages.AddRange(customers.Select(c => new OutboxMessage
        {
            Channel = channel, Recipient = channel == MessageChannel.Email ? c.Email! : c.Mobile, Subject = salon,
            Body = message.Replace("{name}", c.FullName), NextAttemptUtc = due
        }));
        db.Audit("Campaign queued", $"{segment} {channel}: {customers.Count}");
        await db.SaveChangesAsync();
        return Done($"{customers.Count} messages {(sendAt is null ? "queued" : "scheduled")}. Delivery status appears below.");
    }

    /// <summary>A reminder about money owed is about the customer's own bill, so it does not need marketing consent.</summary>
    [HttpPost]
    public async Task<IActionResult> PaymentReminders(MessageChannel channel)
    {
        if (!sender.IsConfigured(channel)) throw new BusinessException($"{channel} is not set up, so nothing can be sent.");
        var owing = await db.Invoices.AsNoTracking().Include(i => i.Customer)
            .Where(i => i.Status == InvoiceStatus.Finalized && i.CustomerId != null && i.Paid < i.Total - i.Credited).ToListAsync();
        var salon = await db.Tenants.AsNoTracking().Where(x => x.Id == TenantId).Select(x => x.Name).SingleAsync();
        var added = 0;
        foreach (var g in owing.GroupBy(i => i.CustomerId))
        {
            var c = g.First().Customer!;
            var to = channel == MessageChannel.Email ? c.Email : c.Mobile;
            var key = $"due:{c.Id}:{clock.Today:yyyyMMdd}:{channel}";
            if (string.IsNullOrEmpty(to) || await db.Messages.AnyAsync(m => m.DedupeKey == key)) continue;
            db.Messages.Add(new OutboxMessage { Channel = channel, Recipient = to, Subject = salon, DedupeKey = key, NextAttemptUtc = clock.UtcNow,
                Body = $"Hello {c.FullName}, a balance of {Prefs.Symbol}{g.Sum(i => i.Balance):N2} is due at {salon}. Thank you." });
            added++;
        }
        await db.SaveChangesAsync();
        return Done($"{added} payment reminders queued.");
    }

    [HttpPost]
    public async Task<IActionResult> SaveTemplate(string? name, string? body)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || string.IsNullOrWhiteSpace(body) || body.Length > 600) throw new BusinessException("Name the template and write up to 600 characters.");
        var row = await db.Templates.SingleOrDefaultAsync(x => x.Name == name.Trim());
        if (row is null) db.Templates.Add(row = new MessageTemplate { Name = name.Trim() });
        row.Body = body.Trim();
        await db.SaveChangesAsync();
        return Done("Template saved.");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveTemplate(int id) =>
        await db.Templates.Where(x => x.Id == id).ExecuteDeleteAsync() == 0 ? NotFound() : Done("Template removed.");

    [HttpPost]
    public async Task<IActionResult> WinBack(bool on, int days)
    {
        var salon = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        salon.AutoWinBack = on;
        salon.WinBackDays = Math.Clamp(days, 30, 365);
        db.Audit("Win-back setting", on ? $"On after {salon.WinBackDays} days" : "Off");
        await db.SaveChangesAsync();
        return Done(on ? $"A we-miss-you message will go to opted-in customers {salon.WinBackDays} days after their last bill, once per lapse." : "Win-back messages switched off.");
    }

    [HttpPost]
    public async Task<IActionResult> Greetings(bool send)
    {
        var salon = await db.Tenants.SingleAsync(t => t.Id == TenantId);
        salon.SendGreetings = send;
        await db.SaveChangesAsync();
        return Done(send ? "Greetings will be sent on the day." : "Greetings switched off.");
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id) =>
        await db.Messages.Where(x => x.Id == id && x.Status == MessageStatus.Queued).ExecuteDeleteAsync() == 0 ? NotFound() : Done("Message cancelled.");

    [HttpPost]
    public async Task<IActionResult> Retry(int id)
    {
        var m = await db.Messages.SingleOrDefaultAsync(x => x.Id == id && (x.Status == MessageStatus.Failed || x.Status == MessageStatus.NotConfigured));
        if (m is null) return NotFound();
        (m.Status, m.Attempts, m.NextAttemptUtc, m.Error) = (MessageStatus.Queued, 0, clock.UtcNow, null);
        await db.SaveChangesAsync();
        return Done("Queued again.");
    }
}
