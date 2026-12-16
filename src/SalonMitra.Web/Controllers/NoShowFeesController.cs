using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

public record NoShowPage(IReadOnlyList<NoShowFee> Fees, IReadOnlyList<Appointment> Upcoming, Tenant Salon);

/// <summary>Deposits for upcoming bookings and the fees charged to customers who did not come.</summary>
[Authorize(Policy = Policies.Appointments), RequireFeature(Features.Appointments)]
public class NoShowFeesController(AppDbContext db, NoShowService noShow, SalonClock clock, SalonMitra.Domain.Interfaces.ITenantContext tenant) : Controller
{
    public async Task<IActionResult> Index()
    {
        var fees = await db.NoShowFees.AsNoTracking().Include(f => f.Customer).OrderByDescending(f => f.Id).Take(100).ToListAsync();
        var now = clock.UtcNow;
        var upcoming = await db.Appointments.AsNoTracking().Include(a => a.Customer).Include(a => a.Employee)
            .Where(a => a.StartUtc >= now.AddHours(-3) && (a.Status == AppointmentStatus.Confirmed || a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.CheckedIn))
            .OrderBy(a => a.StartUtc).Take(100).ToListAsync();
        return View(new NoShowPage(fees, upcoming, await db.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenant.TenantId)));
    }

    [HttpPost]
    public async Task<IActionResult> Deposit(int appointmentId, decimal amount, PaymentMode mode)
    {
        await noShow.TakeDepositAsync(appointmentId, amount, mode);
        TempData["Success"] = $"Deposit of {amount:0.00} taken. It counts towards the bill, or covers the no-show fee.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Owner)]
    public async Task<IActionResult> Waive(int id, string? note)
    {
        await noShow.WaiveAsync(id, note);
        TempData["Success"] = "Fee waived. The deposit and wallet money went back to the customer's wallet and any debt was reversed.";
        return RedirectToAction(nameof(Index));
    }
}
