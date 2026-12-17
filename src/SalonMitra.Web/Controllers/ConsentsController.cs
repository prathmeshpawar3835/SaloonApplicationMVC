using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record ConsentsPage(IReadOnlyList<ConsentRecord> Records, IReadOnlyList<ConsentTemplate> Templates, IReadOnlyList<Customer> Customers, ConsentTemplate Input, int? CustomerId, string Filter);

/// <summary>Consent and health forms: sent to a customer by link, signed on their own phone or at the desk, kept with photos.</summary>
[Authorize(Policy = Policies.Customers), RequireFeature(Features.Customers)]
public class ConsentsController(AppDbContext db, ConsentService consents, SubscriptionService subscriptions, ITenantContext tenant, CustomerService customers) : Controller
{
    public async Task<IActionResult> Index(int? customerId, string filter = "all", int? template = null)
    {
        var records = db.ConsentRecords.AsNoTracking().Include(r => r.Customer).AsQueryable();
        if (customerId is int c) records = records.Where(r => r.CustomerId == c);
        records = filter switch
        {
            "pending" => records.Where(r => r.Status == ConsentStatus.Pending),
            "signed" => records.Where(r => r.Status == ConsentStatus.Signed),
            _ => records
        };
        var templates = await db.ConsentTemplates.AsNoTracking().OrderBy(t => t.Title).ToListAsync();
        var input = templates.FirstOrDefault(t => t.Id == template) ?? new ConsentTemplate();
        return View(new ConsentsPage(await records.OrderByDescending(r => r.Id).Take(150).ToListAsync(), templates,
            await db.Customers.AsNoTracking().OrderBy(x => x.FullName).Take(500).ToListAsync(), input, customerId, filter));
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> SaveTemplate(int id, string title, string body, string? questions, bool isActive)
    {
        await consents.SaveTemplateAsync(id, title, body, questions, isActive);
        TempData["Success"] = "Form saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Send(int? customerId, string? newName, string? newMobile, int templateId)
    {
        var record = await consents.RequestAsync(await customers.ResolveAsync(customerId, newName, newMobile), templateId);
        return RedirectToAction(nameof(Details), new { id = record.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var record = await db.ConsentRecords.AsNoTracking().Include(r => r.Customer).Include(r => r.Photos).SingleOrDefaultAsync(r => r.Id == id);
        if (record is null) return NotFound();
        ViewBag.Link = $"{Request.Scheme}://{Request.Host}/consent/{record.Token}";
        return View(record);
    }

    [HttpPost, RequestSizeLimit(7 * 1024 * 1024)]
    public async Task<IActionResult> Photo(int id, IFormFile? photo, string? caption)
    {
        if (photo is null || photo.Length == 0) throw new BusinessException("Choose a photo.");
        var limit = (await subscriptions.GetStatusAsync(tenant.TenantId ?? 0)).Current?.MaxStorageMb;
        await consents.AddPhotoAsync(id, photo.FileName, photo.OpenReadStream(), caption, limit);
        TempData["Success"] = "Photo added.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        await consents.VoidAsync(id);
        TempData["Success"] = "Form cancelled.";
        return RedirectToAction(nameof(Details), new { id });
    }
}

/// <summary>The page a customer opens from the link. No sign-in: the long random link is the key, it works once and expires.</summary>
[Route("consent/{token:guid}")]
[AllowAnonymous]
public class ConsentSignController(AppDbContext db, ConsentService consents) : Controller
{
    private async Task<ConsentRecord?> LoadAsync(Guid token)
    {
        var tenantId = await db.ConsentRecords.IgnoreQueryFilters().Where(r => r.Token == token).Select(r => (int?)r.TenantId).SingleOrDefaultAsync();
        if (tenantId is null) return null;
        HttpContext.Items[HttpTenantContext.PortalTenant] = tenantId.Value;
        var record = await db.ConsentRecords.AsNoTracking().Include(r => r.Customer).SingleAsync(r => r.Token == token);
        ViewBag.Salon = await db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => t.Name).SingleAsync();
        return record;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(Guid token)
    {
        var record = await LoadAsync(token);
        return record is null ? NotFound() : View(record);
    }

    [HttpPost(""), EnableRateLimiting("login")]
    public async Task<IActionResult> Sign(Guid token, List<string>? answers, string? signedName, bool agreed, bool decline)
    {
        var record = await LoadAsync(token);
        if (record is null) return NotFound();
        var parsed = (answers ?? []).Select(a => a == "Y").ToList();
        try { await consents.SignAsync(token, parsed, signedName, agreed, HttpContext.Connection.RemoteIpAddress?.ToString(), decline); }
        catch (BusinessException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Index), new { token }); }
        return RedirectToAction(nameof(Index), new { token });
    }
}
