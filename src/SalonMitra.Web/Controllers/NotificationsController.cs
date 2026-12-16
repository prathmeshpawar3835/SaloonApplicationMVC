using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Web.Infrastructure;

namespace SalonMitra.Web.Controllers;

[Authorize]
public class NotificationsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index() => View(await db.LatestAsync(User));

    [HttpPost]
    public async Task<IActionResult> ReadAll()
    {
        await db.MarkAllReadAsync(User);
        return RedirectToAction(nameof(Index));
    }
}
