using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Domain.Enums;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;

namespace SalonMitra.Infrastructure.Services;

public record ReviewResult(int Rating, string? GoogleUrl);

/// <summary>Asks customers to rate a finished visit by link, collects the rating, and lets the owner reply.</summary>
public class ReviewService(AppDbContext db, SalonClock clock, IConfiguration config, IMessageSender sender)
{
    public const int ValidDays = 30;

    public string? LinkFor(ReviewRequest request) => config["App:PublicUrl"] is { Length: > 0 } root ? $"{root.TrimEnd('/')}/review/{request.Token}" : null;

    /// <summary>The request for one finished visit; made now if there is none yet.</summary>
    public async Task<ReviewRequest> RequestAsync(int appointmentId)
    {
        var appointment = await db.Appointments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == appointmentId) ?? throw new BusinessException("Appointment not found.");
        if (appointment.Status != AppointmentStatus.Completed) throw new BusinessException("Only a completed visit can be rated.");
        var existing = await db.ReviewRequests.SingleOrDefaultAsync(r => r.AppointmentId == appointmentId);
        if (existing is not null) return existing;
        var request = new ReviewRequest { AppointmentId = appointmentId, CustomerId = appointment.CustomerId, Token = Guid.NewGuid(), ExpiresUtc = clock.UtcNow.AddDays(ValidDays) };
        db.ReviewRequests.Add(request);
        await db.SaveChangesAsync();
        return request;
    }

    /// <summary>Requests for the last week's completed visits that have none yet. Returns how many were made.</summary>
    public async Task<int> RequestRecentAsync()
    {
        var since = clock.UtcNow.AddDays(-7);
        var done = await db.Appointments.AsNoTracking().Where(a => a.Status == AppointmentStatus.Completed && a.StartUtc >= since && a.StartUtc < clock.UtcNow
            && !db.ReviewRequests.Any(r => r.AppointmentId == a.Id) && !db.Reviews.Any(r => r.AppointmentId == a.Id)).Select(a => a.Id).ToListAsync();
        foreach (var id in done) await RequestAsync(id);
        return done.Count;
    }

    /// <summary>
    /// Run by the hourly job, without a signed-in user. For salons that switched it on, makes a request for each visit that
    /// finished two hours to two days ago and puts the link in the message outbox when WhatsApp or SMS is set up.
    /// </summary>
    public async Task<int> QueueAutoAsync(CancellationToken ct = default)
    {
        var salons = await db.Tenants.AsNoTracking().Where(t => t.Status == TenantStatus.Active && t.AutoReviewRequests).ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        if (salons.Count == 0) return 0;
        MessageChannel? channel = sender.IsConfigured(MessageChannel.WhatsApp) ? MessageChannel.WhatsApp : sender.IsConfigured(MessageChannel.Sms) ? MessageChannel.Sms : null;
        var root = config["App:PublicUrl"]?.TrimEnd('/');
        var now = clock.UtcNow;
        var visits = await db.Appointments.IgnoreQueryFilters().AsNoTracking().Include(a => a.Customer)
            .Where(a => a.Status == AppointmentStatus.Completed && a.EndUtc <= now.AddHours(-2) && a.EndUtc >= now.AddDays(-2) && salons.Keys.Contains(a.TenantId)
                && !db.ReviewRequests.IgnoreQueryFilters().Any(r => r.AppointmentId == a.Id) && !db.Reviews.IgnoreQueryFilters().Any(r => r.AppointmentId == a.Id)).Take(200).ToListAsync(ct);
        foreach (var visit in visits)
        {
            var request = new ReviewRequest { TenantId = visit.TenantId, AppointmentId = visit.Id, CustomerId = visit.CustomerId, Token = Guid.NewGuid(), ExpiresUtc = now.AddDays(ValidDays) };
            if (channel is not null && root is { Length: > 0 } && visit.Customer is not null)
            {
                db.Messages.Add(new OutboxMessage
                {
                    TenantId = visit.TenantId, CustomerId = visit.Customer.Id, RequiresMarketingConsent = true, Channel = channel.Value,
                    Recipient = visit.Customer.Mobile, DedupeKey = $"review:{visit.Id}", NextAttemptUtc = now,
                    Body = $"Thank you for visiting {salons[visit.TenantId]}. How was your visit? Rate us here: {root}/review/{request.Token}"
                });
                request.QueuedUtc = now;
            }
            db.ReviewRequests.Add(request);
        }
        await db.SaveChangesAsync(ct);
        return visits.Count;
    }

    /// <summary>The customer's rating from the link. Becomes an ordinary review, and a low one alerts the owner.</summary>
    public async Task<ReviewResult> SubmitAsync(Guid token, int rating, string? comment)
    {
        var request = await db.ReviewRequests.SingleOrDefaultAsync(r => r.Token == token) ?? throw new BusinessException("This link is not valid.");
        if (request.Status == ReviewRequestStatus.Rated) throw new BusinessException("Thank you, you have already rated this visit.");
        if (request.ExpiresUtc < clock.UtcNow) throw new BusinessException("This link has expired.");
        if (rating is < 1 or > 5) throw new BusinessException("Choose 1 to 5 stars.");
        var visit = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == request.AppointmentId);
        var customer = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == request.CustomerId);
        if (!await db.Reviews.AnyAsync(r => r.AppointmentId == visit.Id))
            db.Reviews.Add(new Review { BranchId = visit.BranchId, CustomerId = request.CustomerId, AppointmentId = visit.Id, EmployeeId = visit.EmployeeId, Rating = rating, Comment = Cut(comment, 500) });
        request.Status = ReviewRequestStatus.Rated;
        if (rating <= 2)
            db.Notifications.Add(new Notification { Kind = "Booking", Title = $"{rating}-star rating from {customer.FullName}. Reach out and reply.", Url = "/Owner/Reviews" });
        await db.SaveChangesAsync();
        var google = rating >= 4 ? (await db.Tenants.AsNoTracking().Where(t => t.Id == request.TenantId).Select(t => t.GoogleReviewUrl).SingleAsync()) : null;
        return new(rating, string.IsNullOrWhiteSpace(google) ? null : google);
    }

    public async Task ReplyAsync(int reviewId, string? reply)
    {
        var review = await db.Reviews.SingleOrDefaultAsync(r => r.Id == reviewId) ?? throw new BusinessException("Review not found.");
        if (string.IsNullOrWhiteSpace(reply) || reply.Trim().Length > 500) throw new BusinessException("Write a reply of up to 500 characters.");
        review.OwnerReply = reply.Trim();
        review.RepliedUtc = clock.UtcNow;
        db.Audit("Review reply", $"Review {reviewId}");
        await db.SaveChangesAsync();
    }

    public static bool IsValidGoogleUrl(string? url) => string.IsNullOrWhiteSpace(url) || (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && url.Length <= 400);

    private static string? Cut(string? text, int length) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= length ? text.Trim() : text.Trim()[..length];
}
