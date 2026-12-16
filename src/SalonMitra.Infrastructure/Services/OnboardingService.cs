using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Infrastructure.Services;

public record NewSalon(string Name, string Slug, string OwnerName, string OwnerEmail, string OwnerPassword,
    string BranchName, int PlanId, bool Trial);

/// <summary>Platform operation: runs without a tenant context.</summary>
public partial class OnboardingService(AppDbContext db, UserManager<AppUser> users, SubscriptionService subscriptions)
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();

    public async Task<Tenant> RegisterAsync(NewSalon input)
    {
        var slug = input.Slug.Trim().ToLowerInvariant();
        if (!SlugPattern().IsMatch(slug)) throw new BusinessException("The web address may use small letters, numbers and hyphens only.");
        if (await db.Tenants.AnyAsync(t => t.Slug == slug)) throw new BusinessException("That web address is already taken.");

        await using var tx = await db.Database.BeginTransactionAsync();
        var tenant = new Tenant { Name = input.Name.Trim(), Slug = slug };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        tenant.Code = $"SM{tenant.Id:00000}";
        db.Branches.Add(new Branch { TenantId = tenant.Id, Name = input.BranchName.Trim() });
        await db.SaveChangesAsync();

        var owner = new AppUser { UserName = input.OwnerEmail.Trim(), Email = input.OwnerEmail.Trim(), FullName = input.OwnerName.Trim(), TenantId = tenant.Id };
        Ensure(await users.CreateAsync(owner, input.OwnerPassword));
        Ensure(await users.AddToRoleAsync(owner, Roles.Owner));
        await subscriptions.AssignAsync(tenant.Id, input.PlanId, input.Trial);
        db.Audit("Salon registered", tenant.Name, tenant.Id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return tenant;
    }

    public static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new BusinessException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
