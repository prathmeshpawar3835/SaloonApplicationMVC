using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record CommissionScreen(IReadOnlyList<CommissionRule> Rules, IReadOnlyList<CommissionSlab> Slabs, IReadOnlyList<Domain.Entities.Employee> Staff,
    IReadOnlyList<SalonService> Services, IReadOnlyList<Product> Products, IReadOnlyList<StaffRole> Roles);

public record ProfileScreen(Domain.Entities.Employee Employee, IReadOnlyList<SalonService> Services, IReadOnlyList<Shift> Shifts,
    IReadOnlyList<StoredFile> Documents, IReadOnlyList<Payslip> Payslips, IReadOnlyList<AuditLog> History, PerformanceSummary Performance,
    IReadOnlyList<ItemImage> StylistImages, bool CanPublishStylist);

/// <summary>Commission rules, custom roles and each person's profile.</summary>
[RequireFeature(Features.Staff)]
public class TeamController(AppDbContext db, PerformanceService performance, FileService files, SubscriptionService subscriptions, ImageService images) : OwnerController
{
    [HttpPost, RequireFeature(Features.OnlineBooking)]
    public async Task<IActionResult> SaveStylist(int id, StylistProfileInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid || input.Publish && string.IsNullOrWhiteSpace(input.DisplayName))
            throw new BusinessException("Enter a public display name and check the experience and specializations.");
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == id, ct);
        if (employee is null) return NotFound();
        employee.PublishStylistProfile = input.Publish;
        employee.StylistDisplayName = input.DisplayName?.Trim();
        employee.StylistSpecializations = input.Specializations?.Trim();
        employee.StylistExperienceYears = input.ExperienceYears;
        db.Audit("Settings changes", $"Public stylist profile updated for staff {id}");
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Profile), new { id });
    }

    [HttpPost, RequireFeature(Features.OnlineBooking)]
    public async Task<IActionResult> AddStylistImage(int id, string kind, IFormFile? photo, CancellationToken ct)
    {
        if (kind is not ("stylist" or "stylist-portfolio") || photo is not { Length: > 0 })
            throw new BusinessException("Choose a picture to upload.");
        if (!await db.Employees.AnyAsync(e => e.Id == id, ct)) return NotFound();
        var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
        await using var content = photo.OpenReadStream();
        await images.AddAsync(kind, id, photo.FileName, content, .5m, .5m, 1m, null, limit);
        return RedirectToAction(nameof(Profile), new { id });
    }

    [HttpPost, RequireFeature(Features.OnlineBooking)]
    public async Task<IActionResult> RemoveStylistImage(int id, int imageId, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == id, ct) || !await db.ItemImages.AnyAsync(i =>
            i.Id == imageId && i.ItemId == id && (i.Kind == "stylist" || i.Kind == "stylist-portfolio"), ct)) return NotFound();
        await images.DeleteAsync(imageId);
        return RedirectToAction(nameof(Profile), new { id });
    }

    public async Task<IActionResult> Index() => View(new CommissionScreen(
        await db.CommissionRules.AsNoTracking().OrderBy(r => r.Kind).ThenBy(r => r.Id).ToListAsync(),
        await db.CommissionSlabs.AsNoTracking().OrderBy(s => s.MinRevenue).ToListAsync(),
        await db.Employees.AsNoTracking().OrderBy(e => e.FullName).ToListAsync(),
        await db.Services.AsNoTracking().OrderBy(s => s.Name).ToListAsync(),
        await db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync(),
        await db.StaffRoles.AsNoTracking().OrderBy(r => r.Name).ToListAsync()));

    [HttpPost]
    public async Task<IActionResult> AddRule(int? employeeId, ItemKind kind, int? serviceId, int? productId, decimal percent, decimal amount)
    {
        var itemId = kind == ItemKind.Service ? serviceId : productId;
        if (kind == ItemKind.Membership || percent is < 0 or > 100 || amount < 0 || percent + amount == 0)
            throw new BusinessException("Enter a percentage or a fixed amount for services or products.");
        if (employeeId is int e && !await db.Employees.AnyAsync(x => x.Id == e)) return NotFound();
        if (itemId is int id && !(kind == ItemKind.Service ? await db.Services.AnyAsync(s => s.Id == id) : await db.Products.AnyAsync(p => p.Id == id))) return NotFound();
        db.CommissionRules.Add(new CommissionRule { EmployeeId = employeeId, Kind = kind, ItemId = itemId, Percent = percent, Amount = amount });
        db.Audit("Settings changes", "Commission rule added");
        await db.SaveChangesAsync();
        return Done("Rule added.");
    }

    [HttpPost]
    public async Task<IActionResult> AddSlab(decimal minRevenue, decimal percent)
    {
        if (minRevenue <= 0 || percent is <= 0 or > 100) throw new BusinessException("Enter the revenue level and the percentage.");
        db.CommissionSlabs.Add(new CommissionSlab { MinRevenue = minRevenue, Percent = percent });
        db.Audit("Settings changes", "Commission slab added");
        await db.SaveChangesAsync();
        return Done("Level added.");
    }

    [HttpPost]
    public async Task<IActionResult> Remove(string what, int id)
    {
        var removed = what switch
        {
            "rule" => await db.CommissionRules.Where(x => x.Id == id).ExecuteDeleteAsync(),
            "slab" => await db.CommissionSlabs.Where(x => x.Id == id).ExecuteDeleteAsync(),
            "role" => await db.StaffRoles.Where(x => x.Id == id).ExecuteDeleteAsync(),
            _ => 0
        };
        return removed == 0 ? NotFound() : Done("Removed.");
    }

    [HttpPost]
    public async Task<IActionResult> SaveRole(string? name, List<string> permissions)
    {
        var chosen = permissions.Intersect(Permissions.All).ToList();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60 || chosen.Count == 0) throw new BusinessException("Name the role and tick what it can use.");
        var role = await db.StaffRoles.SingleOrDefaultAsync(r => r.Name == name.Trim());
        if (role is null) db.StaffRoles.Add(role = new StaffRole { Name = name.Trim() });
        role.Permissions = string.Join(',', chosen);
        db.Audit("Permission changes", $"Role {role.Name}: {role.Permissions}");
        await db.SaveChangesAsync();
        return Done("Role saved.");
    }

    public async Task<IActionResult> Profile(int id)
    {
        var e = await db.Employees.AsNoTracking().Include(x => x.Branch).SingleOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound();
        var userName = await db.Users.Where(u => u.Id == e.UserId && u.TenantId == TenantId).Select(u => u.UserName).SingleOrDefaultAsync();
        return View(new ProfileScreen(e,
            await db.Services.AsNoTracking().OrderBy(s => s.Name).ToListAsync(),
            await db.Shifts.AsNoTracking().OrderBy(s => s.Start).ToListAsync(),
            await db.Files.AsNoTracking().Where(f => f.TenantId == TenantId && f.Kind == FileKinds.EmployeeDocument && f.OwnerId == id).OrderByDescending(f => f.Id).ToListAsync(),
            await db.Payslips.AsNoTracking().Where(p => p.EmployeeId == id).OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).Take(12).ToListAsync(),
            await db.AuditLogs.AsNoTracking().Where(a => a.TenantId == TenantId && ((userName != null && a.UserName == userName) || (a.Entity == "Employee" && a.EntityId == id.ToString())))
                .OrderByDescending(a => a.Id).Take(30).ToListAsync(),
            await performance.ForAsync(id, 6),
            await db.ItemImages.AsNoTracking().Where(i => i.ItemId == id && (i.Kind == "stylist" || i.Kind == "stylist-portfolio"))
                .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync(),
            (await subscriptions.GetStatusAsync(TenantId)).Has(Features.OnlineBooking)));
    }

    private IActionResult Back(int id, string message)
    {
        TempData["Success"] = message;
        return RedirectToAction(nameof(Profile), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> SaveProfile(int id, string? code, string? email, DateOnly? joinedOn, DateOnly? leftOn, string? address, string? emergencyContact,
        string? skills, int? shiftId, List<int> services, IFormFile? photo)
    {
        var e = await db.Employees.SingleOrDefaultAsync(x => x.Id == id);
        if (e is null) return NotFound();
        if (leftOn < joinedOn) throw new BusinessException("The leaving date is before the joining date.");
        if (shiftId is int s && !await db.Shifts.AnyAsync(x => x.Id == s)) return NotFound();
        var total = await db.Services.CountAsync();
        var chosen = await db.Services.Where(x => services.Contains(x.Id)).Select(x => x.Id).ToListAsync();
        (e.Code, e.Email, e.JoinedOn, e.LeftOn, e.ShiftId) = (code?.Trim() ?? "", email?.Trim(), joinedOn, leftOn, shiftId);
        (e.Address, e.EmergencyContact, e.Skills) = (address?.Trim(), emergencyContact?.Trim(), skills?.Trim());
        // Every box ticked (or none) means no restriction, so new services are included.
        e.EligibleServices = chosen.Count == 0 || chosen.Count == total ? "" : string.Join(',', chosen);
        if (photo is not null)
        {
            var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
            e.PhotoFileId = (await files.SaveAsync(TenantId, FileKinds.Employee, id, photo.FileName, photo.OpenReadStream(), limit)).Id;
        }
        if (leftOn is not null && leftOn <= DateOnly.FromDateTime(DateTime.UtcNow) && e.IsActive)
        {
            // Resignation closes the sign-in as well.
            e.IsActive = false;
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == e.UserId && u.TenantId == TenantId);
            if (user is not null) { user.IsActive = false; user.SecurityStamp = Guid.NewGuid().ToString(); }
            db.Audit("Staff left", $"{e.FullName} on {leftOn:yyyy-MM-dd}");
        }
        db.Audit("Staff profile saved", e.FullName);
        await db.SaveChangesAsync();
        return Back(id, "Profile saved.");
    }

    [HttpPost]
    public async Task<IActionResult> Document(int id, IFormFile? file)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == id)) return NotFound();
        if (file is null) throw new BusinessException("Choose a file.");
        var limit = (await subscriptions.GetStatusAsync(TenantId)).Current?.MaxStorageMb;
        await files.SaveAsync(TenantId, FileKinds.EmployeeDocument, id, file.FileName, file.OpenReadStream(), limit);
        return Back(id, "Document uploaded.");
    }

    [HttpPost]
    public async Task<IActionResult> RemoveDocument(int id, int fileId)
    {
        if (!await db.Files.AnyAsync(f => f.Id == fileId && f.TenantId == TenantId && f.Kind == FileKinds.EmployeeDocument && f.OwnerId == id)) return NotFound();
        await files.DeleteAsync(fileId, TenantId);
        return Back(id, "Document removed.");
    }
}

public sealed class StylistProfileInput
{
    public bool Publish { get; set; }
    [StringLength(100)] public string? DisplayName { get; set; }
    [StringLength(300)] public string? Specializations { get; set; }
    [Range(0, 80)] public int? ExperienceYears { get; set; }
}
