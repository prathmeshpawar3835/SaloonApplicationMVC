using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Services;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Domain.Entities;

namespace SalonMitra.Web.Areas.Owner.Controllers;

/// <summary>Deletion requests customers made from the shop. The owner reviews each one and records the outcome; nothing is erased automatically.</summary>
public class DataRequestsController(AppDbContext db) : OwnerController
{
    public async Task<IActionResult> Index() => View(await db.DataRequests.AsNoTracking().Include(r => r.Customer).OrderBy(r => r.Status == "Open" ? 0 : 1).ThenByDescending(r => r.Id).Take(200).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Resolve(int id, bool done)
    {
        var request = await db.DataRequests.SingleOrDefaultAsync(r => r.Id == id) ?? throw new BusinessException("Request not found.");
        if (request.Status != "Open") throw new BusinessException("That request is already closed.");
        (request.Status, request.HandledUtc) = (done ? "Done" : "Declined", DateTime.UtcNow);
        db.Audit("Customer data", $"Deletion request {id} marked {request.Status}");
        await db.SaveChangesAsync();
        TempData["Success"] = done ? "Marked as done. Remember to remove the customer's details yourself where the law allows." : "Request declined.";
        return RedirectToAction(nameof(Index));
    }
}
