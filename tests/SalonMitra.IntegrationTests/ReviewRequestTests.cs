using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SalonMitra.Infrastructure.Services;

namespace SalonMitra.IntegrationTests;

[Collection("app")]
public class ReviewRequestTests(AppFixture app)
{
    private record Ctx(int TenantId, int BranchId, int CustomerId, int EmployeeId, int ServiceId);

    private async Task<Ctx> ArrangeAsync(string slug = "glow-studio")
    {
        await using var platform = app.Db(new FakeTenant(null));
        var id = (await platform.Tenants.SingleAsync(t => t.Slug == slug)).Id;
        await using var db = app.Db(new FakeTenant(id));
        var branch = (await db.Branches.FirstAsync()).Id;
        return new(id, branch, (await db.Customers.FirstAsync()).Id, (await db.Employees.FirstAsync(e => e.BranchId == branch && e.IsActive)).Id, (await db.Services.FirstAsync()).Id);
    }

    private ReviewService Reviews(AppDbContext db, string? publicUrl = "https://salon.example") =>
        new(db, app.Clock, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicUrl"] = publicUrl }).Build(), new Sender());

    private class Sender : IMessageSender
    {
        public bool IsConfigured(MessageChannel channel) => channel == MessageChannel.WhatsApp;
        public Task<SendResult> SendAsync(MessageChannel channel, string to, string? subject, string body, CancellationToken ct = default) => Task.FromResult(new SendResult(true, false, null));
    }

    private async Task<int> VisitAsync(Ctx c, AppointmentStatus status, TimeSpan endedAgo)
    {
        await using var db = app.Db(new FakeTenant(c.TenantId));
        var end = app.Clock.UtcNow - endedAgo;
        var a = new Appointment { BranchId = c.BranchId, CustomerId = c.CustomerId, EmployeeId = c.EmployeeId, StartUtc = end.AddMinutes(-30), EndUtc = end, Status = status };
        db.Appointments.Add(a);
        await db.SaveChangesAsync();
        return a.Id;
    }

    [Fact]
    public async Task A_rating_becomes_a_review_once_and_a_low_one_alerts_the_owner_and_a_high_one_gets_the_google_link()
    {
        var c = await ArrangeAsync();
        await using (var db = app.Db(new FakeTenant(c.TenantId))) { (await db.Tenants.SingleAsync(t => t.Id == c.TenantId)).GoogleReviewUrl = "https://g.page/r/test"; await db.SaveChangesAsync(); }
        var visit1 = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(3));
        var visit2 = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(3));
        await using var db1 = app.Db(new FakeTenant(c.TenantId));
        var good = await Reviews(db1).RequestAsync(visit1);
        Assert.Equal(good.Id, (await Reviews(db1).RequestAsync(visit1)).Id); // asking twice never makes a second request
        Assert.Equal(1, await db1.ReviewRequests.CountAsync(r => r.AppointmentId == visit1));

        var result = await Reviews(db1).SubmitAsync(good.Token, 5, "Lovely");
        Assert.Equal("https://g.page/r/test", result.GoogleUrl);
        await Assert.ThrowsAsync<BusinessException>(() => Reviews(db1).SubmitAsync(good.Token, 5, "again"));
        await using var check = app.Db(new FakeTenant(c.TenantId));
        Assert.Equal("Lovely", (await check.Reviews.SingleAsync(r => r.AppointmentId == visit1)).Comment);

        var bad = await Reviews(check).RequestAsync(visit2);
        var low = await Reviews(check).SubmitAsync(bad.Token, 1, "Waited long");
        Assert.Null(low.GoogleUrl);
        Assert.Contains(await check.Notifications.ToListAsync(), n => n.Title.StartsWith("1-star rating"));
        await Assert.ThrowsAsync<BusinessException>(() => Reviews(check).SubmitAsync(Guid.NewGuid(), 4, null));
        await using var again = app.Db(new FakeTenant(c.TenantId));
        var third = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(3));
        var thirdRequest = await Reviews(again).RequestAsync(third);
        await Assert.ThrowsAsync<BusinessException>(() => Reviews(again).SubmitAsync(thirdRequest.Token, 6, null));
    }

    [Fact]
    public async Task Only_a_completed_visit_can_be_rated_and_an_expired_link_is_refused()
    {
        var c = await ArrangeAsync();
        var cancelled = await VisitAsync(c, AppointmentStatus.Cancelled, TimeSpan.FromHours(3));
        await using var db = app.Db(new FakeTenant(c.TenantId));
        await Assert.ThrowsAsync<BusinessException>(() => Reviews(db).RequestAsync(cancelled));
        var done = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(3));
        var request = await Reviews(db).RequestAsync(done);
        request.ExpiresUtc = app.Clock.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();
        var expired = await Assert.ThrowsAsync<BusinessException>(() => Reviews(db).SubmitAsync(request.Token, 5, null));
        Assert.Contains("expired", expired.Message);
    }

    [Fact]
    public async Task The_hourly_job_asks_only_salons_that_switched_it_on_only_for_visits_that_ended_two_hours_ago_and_queues_the_message_once()
    {
        var c = await ArrangeAsync();
        var urban = await ArrangeAsync("urban-cuts");
        var recent = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromMinutes(30));
        var ready = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(5));
        var other = await VisitAsync(urban, AppointmentStatus.Completed, TimeSpan.FromHours(5));
        async Task SetAsync(Ctx x, bool on) { await using var db = app.Db(new FakeTenant(x.TenantId)); (await db.Tenants.SingleAsync(t => t.Id == x.TenantId)).AutoReviewRequests = on; await db.SaveChangesAsync(); }
        await SetAsync(c, true);
        await SetAsync(urban, false);
        try
        {
            await using var job = app.Db(new FakeTenant(null));
            Assert.True(await Reviews(job).QueueAutoAsync() >= 1);
            await using var check = app.Db(new FakeTenant(c.TenantId));
            Assert.NotNull((await check.ReviewRequests.SingleAsync(r => r.AppointmentId == ready)).QueuedUtc);
            Assert.False(await check.ReviewRequests.AnyAsync(r => r.AppointmentId == recent));
            Assert.Contains(await check.Messages.ToListAsync(), m => m.DedupeKey == $"review:{ready}" && m.Body.Contains("/review/"));
            await using var elsewhere = app.Db(new FakeTenant(urban.TenantId));
            Assert.False(await elsewhere.ReviewRequests.AnyAsync(r => r.AppointmentId == other));

            await using var again = app.Db(new FakeTenant(null));
            await Reviews(again).QueueAutoAsync();
            Assert.Equal(1, await check.Messages.CountAsync(m => m.DedupeKey == $"review:{ready}"));
        }
        finally { await SetAsync(c, false); }
    }

    [Fact]
    public async Task The_public_link_page_and_the_owner_page_work_end_to_end_and_replies_are_saved()
    {
        var c = await ArrangeAsync();
        var visit = await VisitAsync(c, AppointmentStatus.Completed, TimeSpan.FromHours(4));
        await using var db = app.Db(new FakeTenant(c.TenantId));
        var request = await Reviews(db).RequestAsync(visit);

        var anonymous = app.Browser();
        Assert.Contains("How was your visit?", await anonymous.GetStringAsync($"/review/{request.Token}"));
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/review/{Guid.NewGuid()}")).StatusCode);
        var token = await AppFixture.TokenAsync(anonymous, $"/review/{request.Token}");
        var page = await (await anonymous.PostAsync($"/review/{request.Token}", AppFixture.Form(("__RequestVerificationToken", token), ("rating", "4"), ("comment", "Nice colour work")))).Content.ReadAsStringAsync();
        Assert.Contains("Thank you", page);

        var owner = await app.SignInAsync("owner@glow.test", "Owner");
        var html = await owner.GetStringAsync("/Owner/Reviews");
        Assert.Contains("Nice colour work", html);
        var reviewId = (await app.Db(new FakeTenant(c.TenantId)).Reviews.SingleAsync(r => r.AppointmentId == visit)).Id;
        var ownerToken = await AppFixture.TokenAsync(owner, "/Owner/Reviews");
        var reply = await owner.PostAsync("/Owner/Reviews/Reply", AppFixture.Form(("__RequestVerificationToken", ownerToken), ("id", reviewId.ToString()), ("reply", "Thank you, see you soon!")));
        Assert.Equal(HttpStatusCode.Redirect, reply.StatusCode);
        Assert.Equal("Thank you, see you soon!", (await app.Db(new FakeTenant(c.TenantId)).Reviews.SingleAsync(r => r.Id == reviewId)).OwnerReply);
    }
}
