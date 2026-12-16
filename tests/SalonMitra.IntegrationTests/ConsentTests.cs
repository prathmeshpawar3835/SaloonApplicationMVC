using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Services;
using SkiaSharp;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ConsentTests(AppFixture app)
{
    private async Task<int> TenantAsync(string slug)
    {
        await using var platform = app.Db(new FakeTenant(null));
        return (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
    }

    private ConsentService Service(AppDbContext db) =>
        new(db, app.Clock, new FileService(db, (IConfiguration)app.Services.GetService(typeof(IConfiguration))!));

    private async Task<(int TenantId, int CustomerId, int TemplateId)> ArrangeAsync(string questions = "Any allergies?\nAre you pregnant?")
    {
        var tenant = await TenantAsync("glow-studio");
        await using var db = app.Db(new FakeTenant(tenant));
        var customer = (await db.Customers.FirstAsync()).Id;
        var template = await Service(db).SaveTemplateAsync(0, "Colour patch test " + Guid.NewGuid().ToString("N")[..6], "I understand the risks of hair colour.", questions, true);
        return (tenant, customer, template.Id);
    }

    [Fact]
    public async Task A_customer_signs_with_answers_and_the_text_stays_as_it_was_when_signed()
    {
        var (tenant, customer, templateId) = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var record = await Service(db).RequestAsync(customer, templateId);
        Assert.Equal(ConsentStatus.Pending, record.Status);

        await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(record.Token, [true], "Asha", true, null));        // missing an answer
        await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(record.Token, [true, false], "A", true, null));     // name too short
        await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(record.Token, [true, false], "Asha Patil", false, null)); // not agreed

        await Service(db).SignAsync(record.Token, [true, false], "Asha Patil", true, "203.0.113.5");
        await Service(db).SaveTemplateAsync(templateId, "Changed title", "Changed text", "Only one?", true);
        await using var check = app.Db(new FakeTenant(tenant));
        var saved = await check.ConsentRecords.SingleAsync(r => r.Id == record.Id);
        Assert.Equal((ConsentStatus.Signed, "Y,N", "Asha Patil"), (saved.Status, saved.Answers, saved.SignedName));
        Assert.Equal("I understand the risks of hair colour.", saved.Body);
        Assert.NotEqual("Changed title", saved.Title);
        await Assert.ThrowsAsync<BusinessException>(() => Service(check).SignAsync(record.Token, [true, false], "Asha Patil", true, null));
    }

    [Fact]
    public async Task Expired_voided_and_unknown_links_cannot_be_signed_and_declining_is_recorded()
    {
        var (tenant, customer, templateId) = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var old = await Service(db).RequestAsync(customer, templateId);
        (await db.ConsentRecords.SingleAsync(r => r.Id == old.Id)).ExpiresUtc = app.Clock.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();
        var expired = await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(old.Token, [true, true], "Asha Patil", true, null));
        Assert.Contains("expired", expired.Message);

        var voided = await Service(db).RequestAsync(customer, templateId);
        await Service(db).VoidAsync(voided.Id);
        await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(voided.Token, [true, true], "Asha Patil", true, null));
        await Assert.ThrowsAsync<BusinessException>(() => Service(db).SignAsync(Guid.NewGuid(), [true, true], "Asha Patil", true, null));

        var declined = await Service(db).RequestAsync(customer, templateId);
        await Service(db).SignAsync(declined.Token, [], null, false, null, decline: true);
        Assert.Equal(ConsentStatus.Declined, (await app.Db(new FakeTenant(tenant)).ConsentRecords.SingleAsync(r => r.Id == declined.Id)).Status);
    }

    [Fact]
    public async Task Forms_photos_and_links_stay_inside_their_own_salon()
    {
        var (tenant, customer, templateId) = await ArrangeAsync();
        var urban = await TenantAsync("urban-cuts");
        await using var db = app.Db(new FakeTenant(tenant));
        var record = await Service(db).RequestAsync(customer, templateId);
        using var bitmap = new SKBitmap(60, 40);
        bitmap.Erase(SKColors.Pink);
        using var png = new MemoryStream(SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100).ToArray());
        var photo = await Service(db).AddPhotoAsync(record.Id, "patch.png", png, "Patch test, 24h", null);
        Assert.True(photo.FileId > 0);

        await using var other = app.Db(new FakeTenant(urban));
        Assert.Empty(await other.ConsentRecords.ToListAsync());
        Assert.Empty(await other.ConsentTemplates.Where(t => t.Id == templateId).ToListAsync());
        await Assert.ThrowsAsync<BusinessException>(() => Service(other).RequestAsync(customer, templateId));
        await Assert.ThrowsAsync<BusinessException>(() => Service(other).SignAsync(record.Token, [true, true], "Asha Patil", true, null));
    }

    [Fact]
    public async Task The_public_page_opens_without_signing_in_and_signing_it_works_through_the_real_form()
    {
        var (tenant, customer, templateId) = await ArrangeAsync();
        await using var db = app.Db(new FakeTenant(tenant));
        var record = await Service(db).RequestAsync(customer, templateId);

        var anonymous = app.Browser();
        var html = await anonymous.GetStringAsync($"/consent/{record.Token}");
        Assert.Contains(record.Title, html);
        Assert.Contains("Any allergies?", html);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/consent/{Guid.NewGuid()}")).StatusCode);

        var token = await AppFixture.TokenAsync(anonymous, $"/consent/{record.Token}");
        var posted = await anonymous.PostAsync($"/consent/{record.Token}", AppFixture.Form(("__RequestVerificationToken", token), ("answers[0]", "N"), ("answers[1]", "N"), ("agreed", "true"), ("signedName", "Meena Rao")));
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        await using var check = app.Db(new FakeTenant(tenant));
        Assert.Equal("Meena Rao", (await check.ConsentRecords.SingleAsync(r => r.Id == record.Id)).SignedName);

        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        Assert.Contains("Meena Rao", await owner.GetStringAsync($"/Consents/Details/{record.Id}"));
        Assert.Contains("Consent forms", await owner.GetStringAsync("/Consents"));
    }
}
