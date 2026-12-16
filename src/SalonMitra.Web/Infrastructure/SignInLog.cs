using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Identity;

namespace SalonMitra.Web.Infrastructure;

public static class SignInLog
{
    /// <summary>Saved with the caller's next SaveChanges.</summary>
    public static void RecordSignIn(this AppDbContext db, HttpContext http, AppUser? user, string email, string outcome)
    {
        var device = http.Request.Headers.UserAgent.ToString();
        db.Logins.Add(new LoginEvent
        {
            UserId = user?.Id, TenantId = user?.TenantId, Email = email.Length > 256 ? email[..256] : email, Outcome = outcome,
            IpAddress = http.Connection.RemoteIpAddress?.ToString(), Device = device.Length > 200 ? device[..200] : device, CreatedDate = DateTime.UtcNow
        });
    }
}
