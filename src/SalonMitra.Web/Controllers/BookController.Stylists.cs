using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Controllers;

public record StylistService(int Id, string Name, int Duration, decimal Price);
public record StylistPicture(int Id, string Kind);
public record FavouriteStylist(int Id, string? Name);
public record StylistScreen(int Id, string Name, string? Specializations, int? Experience, int BranchId, string Branch,
    double? Rating, int Reviews, IReadOnlyList<StylistService> Services, IReadOnlyList<StylistPicture> Pictures, bool IsSaved);

public partial class BookController
{
    private IQueryable<Employee> PublishedStylists() => db.Employees.Where(e => e.IsActive && e.PublishStylistProfile
        && e.StylistDisplayName != null && e.Branch!.IsActive);

    [HttpGet("stylists/{id:int}"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Stylist(int id, CancellationToken ct)
    {
        var employee = await PublishedStylists().AsNoTracking().Where(e => e.Id == id)
            .Select(e => new { e.Id, Name = e.StylistDisplayName!, e.StylistSpecializations, e.StylistExperienceYears,
                e.BranchId, BranchName = e.Branch!.Name, e.EligibleServices }).SingleOrDefaultAsync(ct);
        if (employee is null) return NotFound();

        var eligible = employee.EligibleServices.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(value => int.TryParse(value, out var serviceId) ? serviceId : 0).ToArray();
        var catalog = from service in db.Services.AsNoTracking()
                      join setting in db.ServiceBranches.AsNoTracking().Where(s => s.BranchId == employee.BranchId)
                          on service.Id equals setting.ServiceId into settings
                      from setting in settings.DefaultIfEmpty()
                      where service.IsActive && (eligible.Length == 0 || eligible.Contains(service.Id))
                          && (setting == null || setting.Available)
                      orderby service.Name
                      select new StylistService(service.Id, service.Name, service.DurationMinutes, setting.Price ?? service.Price);

        var ratings = from review in db.Reviews
                      join visit in db.Appointments on new { review.TenantId, review.BranchId, review.EmployeeId, review.CustomerId, review.AppointmentId }
                          equals new { visit.TenantId, visit.BranchId, visit.EmployeeId, visit.CustomerId, AppointmentId = visit.Id }
                      where review.EmployeeId == id && visit.Status == AppointmentStatus.Completed
                      group review.Rating by review.EmployeeId into groupRatings
                      select new { Count = groupRatings.Count(), Average = groupRatings.Average() };
        var scores = await ratings.SingleOrDefaultAsync(ct);
        var pictures = await db.ItemImages.AsNoTracking().Where(i => i.ItemId == id && (i.Kind == "stylist" || i.Kind == "stylist-portfolio"))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => new StylistPicture(i.Id, i.Kind)).ToListAsync(ct);
        var saved = _me is not null && await db.SavedStylists.AnyAsync(row => row.CustomerId == _me.Id && row.EmployeeId == id, ct);
        return View(new StylistScreen(id, employee.Name, employee.StylistSpecializations, employee.StylistExperienceYears,
            employee.BranchId, employee.BranchName, scores?.Average, scores?.Count ?? 0, await catalog.ToListAsync(ct), pictures, saved));
    }

    [HttpGet("stylists/favourites"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> FavouriteStylists(CancellationToken ct)
    {
        if (_me is null) return RedirectToAction(nameof(Login), new { slug = _salon.Slug, returnUrl = Request.Path.Value });
        var published = PublishedStylists();
        if (ViewBag.CanBook is not true) published = published.Where(_ => false);
        var saved = from row in db.SavedStylists.AsNoTracking()
                    where row.CustomerId == _me.Id
                    join employee in published on row.EmployeeId equals employee.Id into available
                    from employee in available.DefaultIfEmpty()
                    orderby row.Id descending
                    select new FavouriteStylist(row.EmployeeId, employee.StylistDisplayName);
        return View(await saved.ToListAsync(ct));
    }

    [HttpPost("stylists/{id:int}/favourite")]
    public async Task<IActionResult> SaveStylist(int id, bool save, string? returnUrl, CancellationToken ct)
    {
        if (_me is null) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync($"saved-stylists:{_salon.Id}:{_me.Id}", ct);
        if (!await db.Customers.AnyAsync(c => c.Id == _me.Id, ct)) return Unauthorized();

        var matching = db.SavedStylists.Where(row => row.CustomerId == _me.Id && row.EmployeeId == id);
        if (save)
        {
            if (ViewBag.CanBook is not true || !await PublishedStylists().AnyAsync(e => e.Id == id, ct)) return NotFound();
            if (!await matching.AnyAsync(ct))
            {
                db.SavedStylists.Add(new SavedStylist { CustomerId = _me.Id, EmployeeId = id });
                await db.SaveChangesAsync(ct);
            }
        }
        else await matching.ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return Back(nameof(FavouriteStylists), returnUrl);
    }
}
