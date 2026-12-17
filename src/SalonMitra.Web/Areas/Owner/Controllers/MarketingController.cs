using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record MarketingScreen(IReadOnlyList<OutboxMessage> History, IReadOnlyDictionary<MessageChannel, bool> Ready,
    IReadOnlyList<MessageTemplate> Templates, IReadOnlyList<string> Tags, IReadOnlyList<string> Groups, bool SendGreetings);
public record CampaignPreview(string Segment, MessageChannel Channel, string Message, DateTime? SendAt,
    int Recipients, IReadOnlyList<string> Names, string Confirmation);

[SalonMitra.Web.Infrastructure.RequireFeature(SalonMitra.Application.BusinessLogic.Features.Marketing)]
public class MarketingController(AppDbContext db, IMessageSender sender, SalonClock clock, IDataProtectionProvider protection) : OwnerController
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
            await db.Tenants.Where(t => t.Id == TenantId).Select(t => t.SendGreetings).SingleAsync()));
    }

    /// <summary>Only customers who agreed to marketing, and not on a channel they refused, are ever included.</summary>
    [HttpPost]
    public async Task<IActionResult> Send(string segment, MessageChannel channel, string? message, int? templateId, DateTime? sendAt,
        string? confirmation, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrEmpty(segment) || !Enum.IsDefined(channel)) return BadRequest();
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
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            segment, channel, message, sendAt,
            Contacts = customers.OrderBy(c => c.Id).Select(c => new { c.Id, c.FullName, Address = channel == MessageChannel.Email ? c.Email : c.Mobile })
        })));
        var protector = protection.CreateProtector("SalonMitra.CampaignConfirmation", TenantId.ToString(), User.FindFirstValue(ClaimTypes.NameIdentifier)!)
            .ToTimeLimitedDataProtector();
        Guid batch = default;
        string? signed = null;
        if (confirmation is { Length: > 0 and <= 1024 })
        {
            try { signed = protector.Unprotect(confirmation); }
            catch (CryptographicException) { }
        }
        if (signed?.Split(':') is not [var batchText, var selection] || !Guid.TryParseExact(batchText, "N", out batch) || selection != fingerprint)
        {
            if (confirmation is not null) ViewBag.SelectionChanged = true;
            var token = protector.Protect($"{Guid.NewGuid():N}:{fingerprint}", TimeSpan.FromMinutes(20));
            return View("Preview", new CampaignPreview(segment, channel, message, sendAt, customers.Count,
                customers.OrderBy(c => c.FullName).Take(10).Select(c => c.FullName).ToList(), token));
        }
        if (customers.Count == 0) return Done("No eligible customers for this campaign.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync($"campaign:{TenantId}:{batch:N}", ct);
        var prefix = $"campaign:{batch:N}:";
        if (await db.Messages.AnyAsync(m => m.DedupeKey != null && m.DedupeKey.StartsWith(prefix), ct))
            return Done("This campaign was already queued.");
        var salon = await db.Tenants.AsNoTracking().Where(x => x.Id == TenantId).Select(x => x.Name).SingleAsync();
        db.Messages.AddRange(customers.Select(c => new OutboxMessage
        {
            CustomerId = c.Id, RequiresMarketingConsent = true, DedupeKey = prefix + c.Id,
            Channel = channel, Recipient = channel == MessageChannel.Email ? c.Email! : c.Mobile, Subject = salon,
            Body = message.Replace("{name}", c.FullName), NextAttemptUtc = due
        }));
        db.Audit("Campaign queued", $"{segment} {channel}: {customers.Count}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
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
            if (string.IsNullOrEmpty(to) || !MessageQueue.CanSendTo(c, channel, to) || await db.Messages.AnyAsync(m => m.DedupeKey == key)) continue;
            db.Messages.Add(new OutboxMessage { CustomerId = c.Id, Channel = channel, Recipient = to, Subject = salon, DedupeKey = key, NextAttemptUtc = clock.UtcNow,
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
