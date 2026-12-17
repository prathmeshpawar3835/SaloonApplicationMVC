using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record WaitlistPage(IReadOnlyList<WaitlistRow> Rows, IReadOnlyList<Branch> Branches, IReadOnlyList<SalonService> Services, IReadOnlyList<Employee> Staff, IReadOnlyList<Customer> Customers, int? BranchId, bool All, DateOnly Today);

/// <summary>People waiting for a slot, and the free times that fit them right now.</summary>
[Authorize(Policy = Policies.Appointments), RequireFeature(Features.Appointments)]
public class WaitlistController(AppDbContext db, WaitlistService waitlist, ITenantContext tenant, SalonClock clock, CustomerService customers) : Controller
{
    public async Task<IActionResult> Index(int? branchId, bool all = false)
    {
        var mine = tenant.BranchId;
        var branches = await db.Branches.AsNoTracking().Where(b => b.IsActive && (mine == null || b.Id == mine)).ToListAsync();
        var branch = branchId ?? mine ?? branches.FirstOrDefault()?.Id;
        var rows = await waitlist.ListAsync(branch, all);
        var services = await db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
        var staff = await db.Employees.AsNoTracking().Where(e => e.IsActive && e.BranchId == branch).OrderBy(e => e.FullName).ToListAsync();
        var customers = await db.Customers.AsNoTracking().OrderBy(c => c.FullName).Take(500).ToListAsync();
        return View(new WaitlistPage(rows, branches, services, staff, customers, branch, all, clock.Today));
    }

    [HttpPost]
    public async Task<IActionResult> Add(int branchId, int? customerId, string? newName, string? newMobile, int serviceId, int? employeeId, DateOnly date, TimeOnly from, TimeOnly to, string? notes)
    {
        await waitlist.AddAsync(tenant.BranchId ?? branchId, await customers.ResolveAsync(customerId, newName, newMobile), serviceId, employeeId, date, from, to, notes);
        TempData["Success"] = "Added to the waiting list.";
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> Book(int id, TimeOnly time, int employeeId, int? branchId)
    {
        var appointment = await waitlist.BookAsync(id, time, employeeId);
        TempData["Success"] = $"Booked for {clock.ToLocal(appointment.StartUtc):dd MMM, hh:mm tt}.";
        return RedirectToAction(nameof(Index), new { branchId });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, int? branchId)
    {
        await waitlist.CancelAsync(id);
        TempData["Success"] = "Removed from the waiting list.";
        return RedirectToAction(nameof(Index), new { branchId });
    }
}
