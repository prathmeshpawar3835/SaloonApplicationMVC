using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Controllers;

public class FilesController(AppDbContext db, FileService files, ITenantContext tenant) : Controller
{
    [HttpGet("files/{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id);
        if (file is null) return NotFound();
        if (!file.IsPublic)
        {
            // Private files stay inside their salon. Staff documents are for the owner and that person only.
            if (User.Identity?.IsAuthenticated != true) return NotFound();
            // The platform reads ticket attachments of any salon; everything else stays inside its salon.
            if (file.TenantId != tenant.TenantId && !(file.Kind == FileKinds.Ticket && User.IsInRole(Roles.SuperAdmin))) return NotFound();
            if (file.Kind is FileKinds.EmployeeDocument or FileKinds.Expense or FileKinds.Khata && !User.IsInRole(Roles.Owner)
                && !(file.Kind == FileKinds.EmployeeDocument && await db.Employees.AnyAsync(e => e.Id == file.OwnerId && e.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier))))
                return NotFound();
            if (file.Kind == FileKinds.Ticket && !User.IsInRole(Roles.Owner) && !User.IsInRole(Roles.SuperAdmin)) return NotFound();
        }
        var path = files.FullPath(file);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.CacheControl = file.IsPublic ? "public,max-age=3600" : "private,no-store";
        // Documents download; only images display in the page.
        return file.ContentType.StartsWith("image/") ? PhysicalFile(path, file.ContentType) : PhysicalFile(path, file.ContentType, file.Name);
    }
}
