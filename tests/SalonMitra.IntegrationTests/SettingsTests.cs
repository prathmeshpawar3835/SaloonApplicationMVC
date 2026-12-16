using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class SettingsTests(AppFixture app)
{
    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes, string name)
    {
        var page = await client.GetStringAsync("/Owner/Theme");
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new ByteArrayContent(bytes), "logo", name }
        };
        foreach (var (key, value) in new[] { ("BrandName", "Glow"), ("PrimaryColor", "#112233"), ("SidebarColor", "#112233"), ("BackgroundColor", "#FFFFFF"),
            ("TextColor", "#112233"), ("SecondaryColor", "#112233"), ("AccentColor", "#112233"), ("HeaderColor", "#FFFFFF"), ("ButtonColor", "#112233"),
            ("ButtonTextColor", "#FFFFFF"), ("FontFamily", "Inter"), ("FontSize", "15"), ("BorderRadius", "10"), ("Mode", "light") })
            form.Add(new StringContent(value), key);
        return await client.PostAsync("/Owner/Theme/Save", form);
    }

    [Fact]
    public async Task A_disguised_file_is_refused_and_a_real_image_is_kept_as_the_salon_logo()
    {
        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(t => t.Slug == "glow-studio");

        await UploadAsync(owner, "<script>alert(1)</script>"u8.ToArray(), "logo.png");
        Assert.False(await platform.Files.AnyAsync(f => f.TenantId == tenant.Id && f.Kind == "logo"));

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
        await UploadAsync(owner, png, "logo.png");
        var file = await platform.Files.SingleAsync(f => f.TenantId == tenant.Id && f.Kind == "logo");
        Assert.True(file.IsPublic);
        Assert.Contains($"/files/{file.Id}", await owner.GetStringAsync("/Owner/Dashboard"));
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/files/{file.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("mr", "डॅशबोर्ड")]
    [InlineData("hi", "डैशबोर्ड")]
    public async Task The_menu_follows_the_salon_language(string language, string expected)
    {
        await using var platform = app.Db(new FakeTenant(null));
        var tenant = await platform.Tenants.SingleAsync(t => t.Slug == "urban-cuts");
        tenant.Language = language;
        await platform.SaveChangesAsync();
        app.Services.GetService(typeof(Microsoft.Extensions.Caching.Memory.IMemoryCache)).As<Microsoft.Extensions.Caching.Memory.IMemoryCache>().Remove($"prefs:{tenant.Id}");
        var owner = await app.SignInAsync("owner@urban.test", "Owner");
        var page = WebUtility.HtmlDecode(await owner.GetStringAsync("/Owner/Dashboard"));
        tenant.Language = "en";
        await platform.SaveChangesAsync();
        Assert.Contains(expected, page);
    }

    [Fact]
    public void Invoice_numbers_follow_the_salon_settings()
    {
        var salon = new Domain.Entities.Tenant { InvoicePrefix = "GS" };
        Assert.Equal("GS-000007", BillingService.InvoiceNumber(salon, 7, new DateOnly(2026, 3, 31)));
        salon.InvoiceYearInNumber = true;
        Assert.Equal("GS/25-26/000007", BillingService.InvoiceNumber(salon, 7, new DateOnly(2026, 3, 31)));
        Assert.Equal("GS/26-27/000007", BillingService.InvoiceNumber(salon, 7, new DateOnly(2026, 4, 1)));
    }
}

internal static class Casting
{
    public static T As<T>(this object? value) => (T)value!;
}
