using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Interfaces;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.Web.Infrastructure;

public record ThemePreset(string Name, string Primary, string Sidebar, string Background, string Text, string Mode);

public partial class ThemeService(AppDbContext db, ITenantContext tenant, IMemoryCache cache)
{
    public static readonly string[] Fonts = ["Plus Jakarta Sans", "Inter", "Poppins", "Segoe UI", "Georgia"];

    public static readonly ThemePreset[] Presets =
    [
        new("Lavender Premium", "#A78BFA", "#2A1A58", "#FAF8F5", "#2B2A33", "light"),
        new("Premium Black and Gold", "#D4AF77", "#151820", "#F8F6F2", "#1F2430", "light"),
        new("Emerald Green", "#16836B", "#0F2A24", "#F4F8F6", "#17241F", "light"),
        new("Royal Blue", "#2F5BD3", "#101C3D", "#F4F6FB", "#1B2236", "light"),
        new("Luxury Purple", "#7A4FC0", "#1F1533", "#F8F5FC", "#241B35", "light"),
        new("Rose Pink", "#C9507A", "#3A1826", "#FCF5F7", "#33202A", "light"),
        new("Minimal White", "#3D4451", "#2B303A", "#FFFFFF", "#22262E", "light"),
        new("Dark Professional", "#D4AF77", "#0B0D12", "#12141A", "#E8E9ED", "dark"),
    ];

    // Colours end up inside a <style> block, so only plain hex values are ever stored.
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Hex();

    public async Task<ThemeSetting> GetAsync()
    {
        var id = tenant.TenantId;
        // The key carries the salon, so one salon's theme can never be served to another.
        return (await cache.GetOrCreateAsync(Key(id), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return await db.Themes.AsNoTracking().Where(t => t.TenantId == id || t.TenantId == null)
                .OrderByDescending(t => t.TenantId).FirstOrDefaultAsync() ?? new ThemeSetting();
        }))!;
    }

    private static string Key(int? tenantId) => $"theme:{tenantId ?? 0}";

    public async Task SaveAsync(ThemeSetting input)
    {
        if (new[] { input.PrimaryColor, input.SidebarColor, input.BackgroundColor, input.TextColor, input.SecondaryColor, input.AccentColor, input.HeaderColor, input.ButtonColor, input.ButtonTextColor }.Any(c => c is null || !Hex().IsMatch(c)))
            throw new BusinessException("Colours must look like #AABBCC.");
        var name = (input.BrandName ?? "").Trim();
        if (name.Length is 0 or > 60) throw new BusinessException("Enter a brand name of up to 60 characters.");

        var id = tenant.TenantId;
        var theme = await db.Themes.SingleOrDefaultAsync(t => t.TenantId == id);
        if (theme is null) db.Themes.Add(theme = new ThemeSetting { TenantId = id });
        theme.BrandName = name;
        (theme.PrimaryColor, theme.SidebarColor, theme.BackgroundColor, theme.TextColor) = (input.PrimaryColor, input.SidebarColor, input.BackgroundColor, input.TextColor);
        theme.FontFamily = Fonts.Contains(input.FontFamily) ? input.FontFamily : Fonts[0];
        theme.BorderRadius = Math.Clamp(input.BorderRadius, 0, 28);
        theme.Mode = input.Mode is "dark" or "system" ? input.Mode : "light";
        (theme.SecondaryColor, theme.AccentColor, theme.HeaderColor, theme.ButtonColor, theme.ButtonTextColor) = (input.SecondaryColor, input.AccentColor, input.HeaderColor, input.ButtonColor, input.ButtonTextColor);
        theme.FontSize = Math.Clamp(input.FontSize, 13, 19);
        theme.LoginMessage = input.LoginMessage is { Length: > 200 } long_ ? long_[..200] : input.LoginMessage;
        if (input.LogoFileId is not null) theme.LogoFileId = input.LogoFileId;
        if (input.FaviconFileId is not null) theme.FaviconFileId = input.FaviconFileId;
        db.Audit("Theme changed", name);
        await db.SaveChangesAsync();
        Forget(id);
    }

    // A new platform default reaches salons without their own theme within a minute.
    private void Forget(int? tenantId) => cache.Remove(Key(tenantId));

    /// <summary>Removes the salon's own theme so the platform default applies again.</summary>
    public async Task ResetAsync()
    {
        var id = tenant.TenantId;
        var theme = await db.Themes.SingleOrDefaultAsync(t => t.TenantId == id);
        if (theme is null) return;
        db.Themes.Remove(theme);
        db.Audit("Theme reset");
        await db.SaveChangesAsync();
        Forget(id);
    }
}
