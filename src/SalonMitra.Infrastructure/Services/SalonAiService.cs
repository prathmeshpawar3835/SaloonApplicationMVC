using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SalonMitra.Application.BusinessLogic;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SalonMitra.Infrastructure.Integrations;
using SkiaSharp;

namespace SalonMitra.Infrastructure.Services;

public enum SalonAiFeature { BusinessAssistant, CustomerRecommendations, ImagePreviews, WhatsAppBooking }

public sealed class SalonAiService(AppDbContext db, SalonClock clock, SubscriptionService subscriptions,
    IOptions<SalonAiOptions> options, ISalonAi provider)
{
    public const int MaxPhotoBytes = 5 * 1024 * 1024;
    private SalonAiOptions Settings => options.Value;

    public async Task<bool> IsAvailableAsync(SalonAiFeature feature)
    {
        if (!Settings.Enabled || db.CurrentTenantId is not int tenantId || !IsConfigured(feature)) return false;
        var limits = Limits(feature);
        if (limits.Platform <= 0 || limits.Salon <= 0 || (feature != SalonAiFeature.BusinessAssistant && limits.Customer <= 0)) return false;
        var status = await subscriptions.GetStatusAsync(tenantId);
        return status.AllowsChanges && status.Has(Features.Ai);
    }

    public async Task<string> TextAsync(SalonAiFeature feature, int? customerId, string instructions, string input, CancellationToken ct)
    {
        if (feature == SalonAiFeature.ImagePreviews) throw new ArgumentOutOfRangeException(nameof(feature));
        await ReserveAsync(feature, customerId, ct);
        return await provider.TextAsync(instructions, input, ct);
    }

    public async Task<byte[]> PreviewAsync(int customerId, Stream upload, string prompt, CancellationToken ct)
    {
        if (!await IsAvailableAsync(SalonAiFeature.ImagePreviews)) throw new SalonAiUnavailableException();
        using var input = new MemoryStream();
        await upload.CopyToAsync(input, ct);
        var photo = CleanPhoto(input.ToArray());
        await ReserveAsync(SalonAiFeature.ImagePreviews, customerId, ct);
        var preview = await provider.EditImageAsync(prompt, photo, ct);
        return CleanPhoto(preview);
    }

    private bool IsConfigured(SalonAiFeature feature) => feature switch
    {
        SalonAiFeature.BusinessAssistant => Settings.BusinessAssistant && provider.TextAvailable,
        SalonAiFeature.CustomerRecommendations => Settings.CustomerRecommendations && provider.TextAvailable,
        SalonAiFeature.ImagePreviews => Settings.ImagePreviews && provider.ImageAvailable,
        SalonAiFeature.WhatsAppBooking => Settings.WhatsAppBooking && provider.TextAvailable,
        _ => false
    };

    private AiDailyLimits Limits(SalonAiFeature feature) => feature == SalonAiFeature.ImagePreviews ? Settings.ImageLimits : Settings.TextLimits;

    private async Task ReserveAsync(SalonAiFeature feature, int? customerId, CancellationToken ct)
    {
        if (!await IsAvailableAsync(feature) || db.CurrentTenantId is not int tenantId) throw new SalonAiUnavailableException();
        if (feature != SalonAiFeature.BusinessAssistant && (customerId is null ||
            !await db.Customers.AsNoTracking().AnyAsync(customer => customer.Id == customerId, ct))) throw new SalonAiUnavailableException();
        var limits = Limits(feature);
        var image = feature == SalonAiFeature.ImagePreviews;
        var today = DateOnly.FromDateTime(clock.UtcNow);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockAsync($"ai:{today:yyyyMMdd}:{image}", ct);
        var todayByKind = db.AiUsages.IgnoreQueryFilters().Where(row => row.DayUtc == today && row.IsImage == image);
        var salon = todayByKind.Where(row => row.TenantId == tenantId);
        if (await todayByKind.CountAsync(ct) >= limits.Platform || await salon.CountAsync(ct) >= limits.Salon
            || customerId is not null && await salon.CountAsync(row => row.CustomerId == customerId, ct) >= limits.Customer)
            throw new BusinessException("The daily AI usage limit has been reached. Try again tomorrow.");
        // Count the attempt before calling the provider. A timeout can still incur provider charges.
        db.AiUsages.Add(new AiUsage { TenantId = tenantId, CustomerId = customerId, DayUtc = today, IsImage = image });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static byte[] CleanPhoto(byte[] bytes)
    {
        if (bytes.Length is 0 or > MaxPhotoBytes) throw new BusinessException("Choose a photo no larger than 5 MB.");
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)
            || codec.FrameCount > 1 || (long)codec.Info.Width * codec.Info.Height > 16_000_000)
            throw new BusinessException("Choose a single JPEG, PNG or WebP photo up to 16 megapixels.");
        return ImageService.Render(bytes, null, 960, .5, .5, 1, false)
            ?? throw new BusinessException("The photo could not be opened.");
    }
}
