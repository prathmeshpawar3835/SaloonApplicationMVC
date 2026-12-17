using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Areas.Owner.Controllers;

public record PermissionPerson(int EmployeeId, string Name, string Designation, bool Active, IReadOnlyList<string> Granted, IReadOnlyList<int> Branches);
public record PermissionScreen(IReadOnlyList<PermissionPerson> People, PermissionPerson? Selected, IReadOnlyList<(string Name, IReadOnlyList<string> Permissions)> Roles,
    IReadOnlyList<AuditLog> History, IReadOnlyList<Branch> Branches);

/// <summary>
/// One screen to see and change what each staff member may do. Only owners reach it, so nobody can hand out more than they hold,
/// and only people of this salon who are staff (never owners) can be edited.
/// </summary>
[RequireFeature(Features.Staff)]
public class PermissionsController(AppDbContext db, UserManager<AppUser> users) : OwnerController
{
    public async Task<IActionResult> Index(int? id)
    {
        var staff = await db.Employees.AsNoTracking().Where(e => e.UserId != null).OrderBy(e => e.FullName).ToListAsync();
        var userIds = staff.Select(e => e.UserId!).ToList();
        var claims = await db.UserClaims.AsNoTracking().Where(c => userIds.Contains(c.UserId) && c.ClaimType == Permissions.ClaimType).ToListAsync();
        var assigned = await db.StaffBranches.AsNoTracking().Where(x => userIds.Contains(x.UserId)).ToListAsync();
        var people = staff.Select(e => new PermissionPerson(e.Id, e.FullName, e.Designation, e.IsActive,
            claims.Where(c => c.UserId == e.UserId).Select(c => c.ClaimValue!).Order().ToList(),
            assigned.Where(x => x.UserId == e.UserId).Select(x => x.BranchId).Order().ToList())).ToList();
        var selected = people.FirstOrDefault(p => p.EmployeeId == id) ?? people.FirstOrDefault();
        var roles = Permissions.Roles.Select(r => (r.Name, (IReadOnlyList<string>)PermissionCatalog.Normalise(r.Permissions))).ToList();
        roles.AddRange((await db.StaffRoles.AsNoTracking().OrderBy(r => r.Name).ToListAsync()).Select(r => (r.Name, (IReadOnlyList<string>)PermissionCatalog.Normalise(r.Permissions.Split(',', StringSplitOptions.RemoveEmptyEntries)))));
        IReadOnlyList<AuditLog> history = [];
        if (selected is not null)
        {
            var selectedUserId = staff.First(e => e.Id == selected.EmployeeId).UserId;
            var email = await db.Users.AsNoTracking().Where(u => u.Id == selectedUserId).Select(u => u.Email).SingleOrDefaultAsync();
            history = await db.AuditLogs.AsNoTracking().Where(a => a.Action == "Permission changes" && a.Details!.StartsWith(email + ":")).OrderByDescending(a => a.Id).Take(15).ToListAsync();
        }
        return View(new PermissionScreen(people, selected, roles, history, await db.Branches.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync()));
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id, List<string> permissions, List<int>? branches)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.Id == id) ?? throw new BusinessException("Staff member not found.");
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == employee.UserId && u.TenantId == TenantId) ?? throw new BusinessException("This person has no sign-in.");
        // Only staff can be edited here; an owner's rights are not a list of boxes.
        if (!await users.IsInRoleAsync(user, Roles.Employee)) throw new BusinessException("Only staff permissions can be changed here.");
        var wanted = PermissionCatalog.Normalise(permissions);
        var old = (await users.GetClaimsAsync(user)).Where(c => c.Type == Permissions.ClaimType).ToList();
        var before = string.Join(',', old.Select(c => c.Value).Order());
        if (before != string.Join(',', wanted.Order()))
        {
            OnboardingService.Ensure(await users.RemoveClaimsAsync(user, old));
            OnboardingService.Ensure(await users.AddClaimsAsync(user, wanted.Select(p => new System.Security.Claims.Claim(Permissions.ClaimType, p))));
            // Signs the person out so the new permissions apply at once.
            OnboardingService.Ensure(await users.UpdateSecurityStampAsync(user));
            db.Audit("Permission changes", $"{user.Email}: from [{before}] to [{string.Join(',', wanted.Order())}] active={employee.IsActive}");
            await db.SaveChangesAsync();
        }
        await SaveBranchesAsync(user, employee, branches ?? []);
        TempData["Success"] = $"Permissions saved for {employee.FullName}. They were signed out and will get the new menu when they sign in again.";
        return RedirectToAction(nameof(Index), new { id });
    }

    /// <summary>
    /// Several branches means the person may switch between them; they still work in one at a time, so every branch rule keeps working as before.
    /// Fewer than two ticked branches means no switching, and their current branch is left as it is.
    /// </summary>
    private async Task SaveBranchesAsync(AppUser user, SalonMitra.Domain.Entities.Employee employee, List<int> wanted)
    {
        var valid = await db.Branches.Where(b => b.IsActive && wanted.Contains(b.Id)).Select(b => b.Id).ToListAsync();
        var set = valid.Count >= 2 ? valid : [];
        var existing = await db.StaffBranches.Where(x => x.UserId == user.Id).ToListAsync();
        if (existing.Select(x => x.BranchId).Order().SequenceEqual(set.Order())) return;
        db.StaffBranches.RemoveRange(existing);
        foreach (var branch in set) db.StaffBranches.Add(new StaffBranch { UserId = user.Id, BranchId = branch });
        if (set.Count > 0 && (user.BranchId is not int current || !set.Contains(current))) user.BranchId = set[0];
        db.Audit("Permission changes", $"{user.Email}: branches [{string.Join(',', set.Order())}]");
        await db.SaveChangesAsync();
        OnboardingService.Ensure(await users.UpdateAsync(user));
        OnboardingService.Ensure(await users.UpdateSecurityStampAsync(user));
    }
}
