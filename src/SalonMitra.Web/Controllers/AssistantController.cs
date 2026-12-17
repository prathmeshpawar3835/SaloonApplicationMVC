using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Infrastructure.Services.Ai;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record AssistantPage(string Role, string[] Suggestions, List<AiMessage> Messages, bool ModelAvailable, int Left);

/// <summary>The assistant for signed-in people (platform admin, owner, employee). Each person sees only their own conversations.</summary>
[Authorize]
public class AssistantController(AppDbContext db, AssistantService assistant, AiOptions options, SalonClock clock, ITenantContext tenant) : Controller
{
    private string Role => User.IsInRole(Roles.SuperAdmin) ? "SuperAdmin" : User.IsInRole(Roles.Owner) ? "Owner" : "Employee";
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private async Task<AiContext> ContextAsync()
    {
        int? employeeId = null;
        if (Role == "Employee") employeeId = await db.Employees.AsNoTracking().Where(e => e.UserId == UserId).Select(e => (int?)e.Id).SingleOrDefaultAsync();
        return new AiContext(Role, tenant.TenantId, UserId, employeeId, null, null, Role == "Owner", Prefs.Current.Language);
    }

    private async Task<AiConversation> CurrentAsync(bool create)
    {
        var c = await db.AiConversations.Where(x => x.UserId == UserId).OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        if (c is null && create) { c = new AiConversation { UserId = UserId, TenantId = tenant.TenantId, Role = Role, Title = "Assistant chat" }; db.AiConversations.Add(c); await db.SaveChangesAsync(); }
        return c!;
    }

    private async Task<(int User, int Tenant)> UsageAsync()
    {
        var since = clock.ToUtc(clock.Today.ToDateTime(TimeOnly.MinValue));
        var mine = await db.AiMessages.CountAsync(m => m.Author == "user" && m.CreatedDate >= since && m.Conversation!.UserId == UserId);
        var salon = tenant.TenantId is int t ? await db.AiMessages.CountAsync(m => m.Author == "user" && m.CreatedDate >= since && m.Conversation!.TenantId == t) : 0;
        return (mine, salon);
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var c = await CurrentAsync(false);
        var messages = c is null ? [] : await db.AiMessages.AsNoTracking().Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id).Take(30).OrderBy(m => m.Id).ToListAsync();
        var (mine, _) = await UsageAsync();
        return View(new AssistantPage(Role, AssistantService.Suggestions(Role), messages, assistant.ModelAvailable, Math.Max(0, options.DailyLimitPerUser - mine)));
    }

    [HttpPost, EnableRateLimiting("login")]
    public async Task<IActionResult> Ask(string question, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(question)) return BadRequest(new { error = "Please type a question." });
        var c = await CurrentAsync(true);
        var history = await db.AiMessages.AsNoTracking().Where(m => m.ConversationId == c.Id).OrderByDescending(m => m.Id).Take(options.HistoryMessages).OrderBy(m => m.Id)
            .Select(m => new AiChatMessage(m.Author, m.Content)).ToListAsync();
        var (mine, salon) = await UsageAsync();
        var answer = await assistant.AskAsync(await ContextAsync(), question, history.Select(h => h with { Role = h.Role == "user" ? "user" : "assistant" }).ToList(), mine, salon, ct);
        var q = question.Trim(); if (q.Length > 1000) q = q[..1000];
        db.AiMessages.Add(new AiMessage { ConversationId = c.Id, Author = "user", Content = q });
        var reply = new AiMessage { ConversationId = c.Id, Author = "assistant", Content = answer.Text, Source = answer.Source };
        db.AiMessages.Add(reply);
        await db.SaveChangesAsync();
        return Json(new { id = reply.Id, text = answer.Text, source = answer.Source, links = answer.Links ?? [], left = Math.Max(0, options.DailyLimitPerUser - mine - 1) });
    }

    /// <summary>A thumbs up or down on one of the assistant's own answers in this person's chat. It only records a mark; nothing is retrained.</summary>
    [HttpPost]
    public async Task<IActionResult> Feedback(int id, int value)
    {
        if (value is not (1 or -1)) return BadRequest();
        var updated = await db.AiMessages.Where(m => m.Id == id && m.Author == "assistant" && m.Conversation!.UserId == UserId).ExecuteUpdateAsync(u => u.SetProperty(m => m.Feedback, (int?)value));
        return updated == 1 ? Ok() : NotFound();
    }

    [HttpPost]
    public async Task<IActionResult> Clear()
    {
        // The database keeps messages from being orphaned (no cascade), so they go first.
        await db.AiMessages.Where(m => m.Conversation!.UserId == UserId).ExecuteDeleteAsync();
        await db.AiConversations.Where(c => c.UserId == UserId).ExecuteDeleteAsync();
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>The assistant on the customer pages. Visitors get public facts only; a signed-in customer also gets their own bookings and points.</summary>
[Route("assistant/{slug}")]
public class PublicAssistantController(AppDbContext db, AssistantService assistant, SubscriptionService subscriptions) : Controller
{
    [HttpPost("ask"), EnableRateLimiting("login")]
    public async Task<IActionResult> Ask(string slug, string question, CancellationToken ct)
    {
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == slug && t.Status == TenantStatus.Active);
        if (salon is null) return NotFound();
        HttpContext.Items[HttpTenantContext.PortalTenant] = salon.Id;
        if (!(await subscriptions.GetStatusAsync(salon.Id)).AllowsChanges) return BadRequest(new { error = "This salon is not taking online requests right now." });
        int? customerId = null;
        var auth = await HttpContext.AuthenticateAsync(BookController.Scheme);
        if (auth.Succeeded && auth.Principal!.FindFirstValue("salon") == salon.Id.ToString() && int.TryParse(auth.Principal.FindFirstValue("customer"), out var id))
        {
            var me = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id);
            if (me?.PasswordHash is not null && auth.Principal.FindFirstValue("stamp") == BookController.Stamp(me) && (auth.Principal.FindFirstValue("sv") ?? "0") == me.SessionVersion.ToString()) customerId = me.Id;
        }
        var context = new AiContext("Customer", salon.Id, null, null, customerId, salon.Slug, false, Prefs.Current.Language);
        var answer = await assistant.AskAsync(context, question, [], 0, 0, ct);
        return Json(new { text = answer.Text, source = answer.Source, links = answer.Links ?? [] });
    }

    [HttpGet("suggestions")]
    public IActionResult Suggestions() => Json(AssistantService.Suggestions("Customer"));
}
