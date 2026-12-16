using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Controllers;

/// <summary>Salon owners and the platform share these screens; the platform sees every salon's tickets.</summary>
[Authorize(Roles = Roles.Owner + "," + Roles.SuperAdmin)]
public class SupportController(AppDbContext db, FileService files, SubscriptionService subscriptions, Microsoft.AspNetCore.Identity.UserManager<SalonMitra.Infrastructure.Identity.AppUser> users) : Controller
{
    private bool Platform => User.IsInRole(Roles.SuperAdmin);
    private IQueryable<SupportTicket> Tickets => Platform ? db.Tickets.IgnoreQueryFilters() : db.Tickets;

    public async Task<IActionResult> Index()
    {
        ViewBag.Salons = await db.Tenants.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name);
        return View(await Tickets.AsNoTracking().OrderBy(t => t.Status).ThenByDescending(t => t.Id).Take(200).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var ticket = await Tickets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();
        ViewBag.Replies = await db.TicketReplies.IgnoreQueryFilters().AsNoTracking().Where(r => r.SupportTicketId == id && r.TenantId == ticket.TenantId).OrderBy(r => r.Id).ToListAsync();
        if (Platform) ViewBag.Admins = (await users.GetUsersInRoleAsync(SalonMitra.Infrastructure.Identity.Roles.SuperAdmin)).Select(u => (u.Id, u.FullName)).ToList();
        ViewBag.Files = await db.Files.AsNoTracking().Where(f => f.TenantId == ticket.TenantId && f.Kind == FileKinds.Ticket && f.OwnerId == id).OrderBy(f => f.Id).ToListAsync();
        return View(ticket);
    }

    [HttpPost]
    public async Task<IActionResult> Assign(int id, string? adminId)
    {
        if (!Platform) return Forbid();
        var ticket = await Tickets.SingleOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();
        var admin = string.IsNullOrEmpty(adminId) ? null : await users.FindByIdAsync(adminId);
        if (admin is not null && !await users.IsInRoleAsync(admin, SalonMitra.Infrastructure.Identity.Roles.SuperAdmin)) return NotFound();
        (ticket.AssignedToId, ticket.AssignedToName) = (admin?.Id, admin?.FullName);
        if (admin is not null) db.ToOwners("Support", $"Your ticket \"{ticket.Subject}\" is being handled by {admin.FullName}.", $"/Support/Details/{id}", ticket.TenantId);
        db.Audit("Ticket assigned", $"#{id} to {admin?.FullName ?? "nobody"}");
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id });
    }

    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult Help([FromQuery(Name = "for")] string? audience)
        => User.Identity?.IsAuthenticated == true ? View((object?)audience) : Redirect("/");

    private async Task AttachAsync(SupportTicket ticket, IFormFile? attachment)
    {
        if (attachment is null) return;
        var limit = (await subscriptions.GetStatusAsync(ticket.TenantId)).Current?.MaxStorageMb;
        await files.SaveAsync(ticket.TenantId, FileKinds.Ticket, ticket.Id, attachment.FileName, attachment.OpenReadStream(), limit);
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Create(string subject, string category, TicketPriority priority, string body, IFormFile? attachment)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body) || subject.Length > 150 || body.Length > 4000 || !Enum.IsDefined(priority))
            throw new BusinessException("Enter a subject and describe the problem.");
        var ticket = new SupportTicket { Subject = subject.Trim(), Category = category ?? "General", Priority = priority };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        db.TicketReplies.Add(new TicketReply { SupportTicketId = ticket.Id, Body = body.Trim() });
        await db.SaveChangesAsync();
        db.ToPlatform("Support", $"New ticket: {ticket.Subject}", $"/Support/Details/{ticket.Id}");
        await db.SaveChangesAsync();
        await AttachAsync(ticket, attachment);
        return RedirectToAction(nameof(Details), new { id = ticket.Id });
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int id, string? body, TicketStatus? status, IFormFile? attachment)
    {
        var ticket = await Tickets.SingleOrDefaultAsync(t => t.Id == id);
        if (ticket is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(body))
        {
            db.TicketReplies.Add(new TicketReply { TenantId = ticket.TenantId, SupportTicketId = id, Body = body.Trim()[..Math.Min(body.Trim().Length, 4000)], FromPlatform = Platform });
            if (Platform) db.Notifications.Add(new Notification { Kind = "Support", TenantId = ticket.TenantId, Title = $"Support replied: {ticket.Subject}", Url = $"/Support/Details/{id}" });
            else db.ToPlatform("Support", $"Salon replied on ticket #{id}: {ticket.Subject}", $"/Support/Details/{id}");
            // A salon reply reopens a finished ticket.
            if (!Platform && ticket.Status is TicketStatus.Resolved or TicketStatus.Closed) ticket.Status = TicketStatus.Open;
            else if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed) ticket.Status = TicketStatus.Open;
        }
        // The platform sets any status; a salon may only close or reopen.
        if (status is TicketStatus s && Enum.IsDefined(s) && (Platform || s is TicketStatus.Closed or TicketStatus.Open)) ticket.Status = s;
        await db.SaveChangesAsync();
        await AttachAsync(ticket, attachment);
        return RedirectToAction(nameof(Details), new { id });
    }
}
