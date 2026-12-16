using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Web.Infrastructure;

/// <summary>
/// Settings saved from the platform screens, layered over appsettings and environment variables.
/// Secrets are encrypted in the database with the data protection keys.
/// </summary>
public class DbSettingsSource : ConfigurationProvider, IConfigurationSource
{
    public static readonly string[] Keys =
    [
        "App:PublicUrl", "App:AllowSignup", "Razorpay:Mode", "Messaging:Mode",
        "Razorpay:KeyId", "Razorpay:KeySecret", "Razorpay:WebhookSecret",
        "Messaging:Email:Host", "Messaging:Email:Port", "Messaging:Email:From", "Messaging:Email:User", "Messaging:Email:Password",
        "Messaging:WhatsApp:PhoneNumberId", "Messaging:WhatsApp:AccessToken", "Messaging:WhatsApp:Template", "Messaging:WhatsApp:Language",
        "Messaging:Sms:Url", "Messaging:Sms:ApiKey",
        "Backup:Path", "Backup:Hour"
    ];

    public static bool IsSecret(string key) => key.EndsWith("Secret") || key.EndsWith("Password") || key.EndsWith("Token") || key.EndsWith("ApiKey");

    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    public async Task LoadAsync(AppDbContext db, IDataProtectionProvider protection)
    {
        var protector = protection.CreateProtector("platform-settings");
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in await db.PlatformSettings.AsNoTracking().ToListAsync())
        {
            if (!IsSecret(row.Id)) data[row.Id] = row.Value;
            else
            {
                // A value written with other keys cannot be read; it is treated as not set.
                try { data[row.Id] = protector.Unprotect(row.Value); }
                catch (System.Security.Cryptography.CryptographicException) { }
            }
        }
        Data = data;
        OnReload();
    }

    public async Task SaveAsync(AppDbContext db, IDataProtectionProvider protection, string key, string? value)
    {
        if (!Keys.Contains(key)) return;
        var row = await db.PlatformSettings.FindAsync(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            if (row is not null) db.PlatformSettings.Remove(row);
        }
        else
        {
            var stored = IsSecret(key) ? protection.CreateProtector("platform-settings").Protect(value.Trim()) : value.Trim();
            if (row is null) db.PlatformSettings.Add(new PlatformSetting { Id = key, Value = stored });
            else row.Value = stored;
        }
    }
}
