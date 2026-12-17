using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Controllers;

/// <summary>Finds customers for the find-or-add box used on billing, appointments, the waiting list and similar screens.</summary>
[Authorize(Roles = Roles.Owner + "," + Roles.Employee)]
public class CustomerSearchController(AppDbContext db, SalonClock clock) : Controller
{
    private static readonly string[] Needed = [Permissions.Appointments, Permissions.Billing, Permissions.Customers];

    /// <summary>By name or any part of a mobile number, or one customer by id. Only what the person at the counter needs to pick the right one.</summary>
    [HttpGet]
    public async Task<IActionResult> Find(string? q, int? id)
    {
        if (!User.IsInRole(Roles.Owner) && !Needed.Any(p => User.HasClaim(Permissions.ClaimType, p))) return Forbid();
        q = (q ?? "").Trim();
        if (id is null && q.Length < 2) return Json(Array.Empty<object>());
        var digits = new string(q.Where(char.IsDigit).ToArray());
        var found = await db.Customers.AsNoTracking()
            .Where(c => id != null ? c.Id == id : c.FullName.Contains(q) || (digits.Length >= 3 && c.Mobile.Contains(digits)))
            .OrderBy(c => c.FullName).Take(8).ToListAsync();
        var ids = found.Select(c => c.Id).ToList();
        var today = DateOnly.FromDateTime(clock.ToLocal(DateTime.UtcNow));
        var owing = await db.Invoices.AsNoTracking().Where(i => i.CustomerId != null && ids.Contains(i.CustomerId.Value) && i.Status == InvoiceStatus.Finalized && i.Total - i.Credited - i.Paid > 0)
            .GroupBy(i => i.CustomerId!.Value).Select(g => new { Id = g.Key, Due = g.Sum(i => i.Total - i.Credited - i.Paid) }).ToDictionaryAsync(x => x.Id, x => x.Due);
        var members = (await db.Memberships.AsNoTracking().Where(m => ids.Contains(m.CustomerId) && m.Status == MembershipStatus.Active && m.EndsOn >= today).Select(m => m.CustomerId).ToListAsync()).ToHashSet();
        return Json(found.Select(c => new
        {
            c.Id, name = c.FullName, mobile = CustomerService.NoMobile(c.Mobile) ? "" : c.Mobile, points = c.LoyaltyPoints,
            due = owing.GetValueOrDefault(c.Id), member = members.Contains(c.Id)
        }));
    }
}

/// <summary>What the shared customer box needs to know: the field names to post and who is already chosen.</summary>
public record CustomerPick(string IdName = "customerId", string NameField = "newName", string MobileField = "newMobile", int? Selected = null, string? Hint = null);
