using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record QueueDesk(IReadOnlyList<Branch> Branches, int BranchId, IReadOnlyList<QueueEntry> Waiting, IReadOnlyList<QueueToken> Serving, IReadOnlyList<QueueToken> Finished,
    IReadOnlyList<SalonService> Services, IReadOnlyList<Employee> Staff, string JoinUrl, string BoardUrl, IReadOnlyDictionary<int, string> StaffNames);

/// <summary>The reception side of the walk-in queue: add a token, call the next person, finish, cancel or mark no-show.</summary>
[Authorize(Policy = Policies.Appointments), RequireFeature(Features.Appointments)]
public class QueueController(AppDbContext db, QueueService queue, ITenantContext tenant, SalonClock clock) : Controller
{
    public async Task<IActionResult> Index(int? branchId)
    {
        var mine = tenant.BranchId;
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).OrderBy(b => b.Id).ToListAsync();
        var branch = branches.FirstOrDefault(b => b.Id == branchId) ?? branches.FirstOrDefault();
        if (branch is null) return View(new QueueDesk(branches, 0, [], [], [], [], [], "", "", new Dictionary<int, string>()));
        var day = clock.Today;
        var today = await db.QueueTokens.AsNoTracking().Where(q => q.BranchId == branch.Id && q.Day == day).OrderBy(q => q.Number).Take(300).ToListAsync();
        var line = await queue.LineAsync(branch.Id);
        var slug = await db.Tenants.AsNoTracking().Where(t => t.Id == tenant.TenantId).Select(t => t.Slug).SingleAsync();
        var staff = await db.Employees.AsNoTracking().Where(e => e.IsActive && e.BranchId == branch.Id).OrderBy(e => e.FullName).ToListAsync();
        var current = today;
        return View(new QueueDesk(branches, branch.Id, line, current.Where(t => t.Status == QueueStatus.Serving).ToList(),
            current.Where(t => t.Status is QueueStatus.Done or QueueStatus.Cancelled or QueueStatus.NoShow).OrderByDescending(t => t.FinishedUtc).Take(20).ToList(),
            await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(), staff,
            $"{Request.Scheme}://{Request.Host}/queue/{slug}/join?branchId={branch.Id}", $"{Request.Scheme}://{Request.Host}/queue/{slug}/board?branchId={branch.Id}",
            staff.ToDictionary(e => e.Id, e => e.FullName)));
    }

    /// <summary>A printable sheet for the shop wall: a QR code to join the queue or to book online.</summary>
    public async Task<IActionResult> Poster(int? branchId, string kind = "queue")
    {
        var mine = tenant.BranchId;
        var branch = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine) && (branchId == null || b.Id == branchId)).OrderBy(b => b.Id).FirstOrDefaultAsync();
        if (branch is null) return NotFound();
        var salon = await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenant.TenantId);
        var booking = kind == "book";
        var url = booking ? $"{Request.Scheme}://{Request.Host}/book/{salon.Slug}?branchId={branch.Id}" : $"{Request.Scheme}://{Request.Host}/queue/{salon.Slug}/join?branchId={branch.Id}";
        ViewBag.Salon = salon.Name; ViewBag.Branch = branch.Name; ViewBag.Url = url; ViewBag.Booking = booking; ViewBag.BranchId = branch.Id;
        ViewBag.Svg = Barcode.Qr(url);
        return View();
    }

    private int Branch(int branchId) => tenant.BranchId ?? branchId;

    [HttpPost]
    public async Task<IActionResult> Add(int branchId, string name, string? mobile, int? serviceId, bool priority)
    {
        var token = await queue.JoinAsync(Branch(branchId), name, mobile, serviceId, priority, selfJoined: false);
        TempData["Success"] = $"Token {token.Number} given to {token.Name}.";
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> CallNext(int branchId, int? employeeId)
    {
        var token = await queue.CallNextAsync(Branch(branchId), employeeId);
        TempData["Success"] = token is null ? "Nobody is waiting." : $"Token {token.Number}: {token.Name} is being called.";
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> Move(int id, QueueStatus status, int branchId)
    {
        await queue.SetStatusAsync(id, status);
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> Priority(int id, bool priority, int branchId)
    {
        await queue.SetPriorityAsync(id, priority);
        return RedirectToAction(nameof(Index), new { branchId });
    }
}

/// <summary>The customer's side: join from a link or QR on the shop wall, follow your place, leave the queue, and the waiting-room screen.</summary>
[Route("queue/{slug}")]
public class PublicQueueController(AppDbContext db, QueueService queue, SubscriptionService subscriptions) : Controller
{
    private Tenant _salon = null!;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var salon = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == RouteData.Values["slug"] as string && t.Status == TenantStatus.Active);
        if (salon is null) { context.Result = NotFound(); return; }
        HttpContext.Items[HttpTenantContext.PortalTenant] = salon.Id;
        (_salon, ViewBag.Salon, ViewBag.Me) = (salon, salon, null);
        var status = await subscriptions.GetStatusAsync(salon.Id);
        if (!status.AllowsChanges || !status.Has(Features.Appointments)) { context.Result = View("~/Views/Book/Closed.cshtml"); return; }
        await next();
    }

    [HttpGet("join")]
    public async Task<IActionResult> Join(int? branchId)
    {
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Id).ToListAsync();
        ViewBag.Branches = branches;
        ViewBag.BranchId = branches.FirstOrDefault(b => b.Id == branchId)?.Id ?? branches.FirstOrDefault()?.Id;
        ViewBag.Services = await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
        ViewBag.Waiting = ViewBag.BranchId is int b ? (await queue.LineAsync(b)).Count : 0;
        return View();
    }

    [HttpPost("join"), EnableRateLimiting("login")]
    public async Task<IActionResult> Join(int branchId, string name, string mobile, int? serviceId)
    {
        if (string.IsNullOrWhiteSpace(mobile)) throw new BusinessException("Enter your mobile number so the salon can reach you.");
        var token = await queue.JoinAsync(branchId, name, mobile, serviceId, priority: false, selfJoined: true);
        return Redirect($"/queue/{_salon.Slug}/ticket/{token.PublicId}");
    }

    [HttpGet("ticket/{id:guid}")]
    public async Task<IActionResult> Ticket(Guid id)
    {
        var entry = await queue.FindAsync(id);
        if (entry is null) return NotFound();
        ViewBag.Branch = await db.Branches.AsNoTracking().Where(b => b.Id == entry.Token.BranchId).Select(b => b.Name).SingleAsync();
        return View(entry);
    }

    [HttpPost("ticket/{id:guid}/cancel"), EnableRateLimiting("login")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        await queue.CancelByCustomerAsync(id);
        TempData["Success"] = "You have left the queue.";
        return Redirect($"/queue/{_salon.Slug}/ticket/{id}");
    }

    [HttpGet("board")]
    public async Task<IActionResult> Board(int branchId)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive)) return NotFound();
        ViewBag.BranchId = branchId;
        return View(await queue.BoardAsync(branchId));
    }

    [HttpGet("board.json")]
    public async Task<IActionResult> BoardJson(int branchId)
    {
        if (!await db.Branches.AnyAsync(b => b.Id == branchId && b.IsActive)) return NotFound();
        var b = await queue.BoardAsync(branchId);
        Response.Headers.CacheControl = "no-store";
        return Json(new { b.Branch, b.WaitingCount, b.WaitMinutes, serving = b.Serving.Select(s => new { s.Number, s.Name, s.Staff }), waiting = b.Waiting.Select(w => new { w.Number, w.Priority }) });
    }
}
