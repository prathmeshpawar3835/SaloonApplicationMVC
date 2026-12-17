using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;
using SkiaSharp;

namespace SalonMitra.Infrastructure.Services;

/// <summary>
/// Cuts display versions of the owner's pictures. Products keep their whole picture (scaled, never cropped);
/// styles, services, branches, banners and profile pictures are cropped to one fixed ratio around the owner's focal point
/// and zoom. The original file is never changed. Versions are cached on disk, as WebP when the browser accepts it.
/// </summary>
public class ImageService(AppDbContext db, FileService files, IConfiguration config)
{
    public static readonly int[] Widths = [160, 320, 480, 640, 960, 1280, 1600];
    public const int MaxImagesPerItem = 8;

    /// <summary>Width and height of the crop for each kind; null means the picture is not cropped.</summary>
    public static (int W, int H)? Ratio(string kind) => kind switch
    {
        "style" or "stylist-portfolio" => (4, 5), "service" => (4, 3), "branch" => (16, 9), "banner" => (21, 9), "profile" or "stylist" => (1, 1), _ => null
    };

    public static readonly string[] Kinds = ["product", "service", "style", "branch", "banner", "profile", "stylist", "stylist-portfolio"];

    private string CacheRoot => Path.Combine(config["Storage:Path"] ?? Path.Combine(AppContext.BaseDirectory, "uploads"), "variants");

    public async Task<ItemImage> AddAsync(string kind, int itemId, string name, Stream content, decimal fx, decimal fy, decimal zoom, string? alt, int? storageLimitMb = null)
    {
        if (!Kinds.Contains(kind)) throw new BusinessException("Unknown picture type.");
        var tenantId = db.CurrentTenantId ?? throw new UnauthorizedAccessException();
        var limit = kind is "product" or "style" or "stylist-portfolio" ? MaxImagesPerItem : kind == "banner" ? 6 : 1;
        if (await db.ItemImages.CountAsync(i => i.Kind == kind && i.ItemId == itemId) >= limit)
            throw new BusinessException(kind == "stylist-portfolio" ? $"You can upload up to {limit} portfolio pictures."
                : kind is "product" or "style" ? $"A {kind} can have up to {limit} pictures." : "Replace or delete the current picture first.");
        var file = await files.SaveAsync(tenantId, FileKinds.Shop, itemId, name, content, storageLimitMb);
        bool readable;
        using (var codec = SKCodec.Create(files.FullPath(file))) readable = codec is not null;
        if (!readable) { await files.DeleteAsync(file.Id, tenantId); throw new BusinessException("That picture could not be read. Try a JPG, PNG or WEBP file."); }
        var next = (await db.ItemImages.Where(i => i.Kind == kind && i.ItemId == itemId).MaxAsync(i => (int?)i.SortOrder) ?? -1) + 1;
        var image = new ItemImage { Kind = kind, ItemId = itemId, FileId = file.Id, SortOrder = next, Alt = Clean(alt) };
        (image.FocalX, image.FocalY, image.Zoom) = Clamp(fx, fy, zoom);
        db.ItemImages.Add(image);
        await db.SaveChangesAsync();
        return image;
    }

    public async Task UpdateAsync(int id, decimal fx, decimal fy, decimal zoom, string? alt, int? sortOrder)
    {
        var image = await db.ItemImages.SingleOrDefaultAsync(i => i.Id == id) ?? throw new BusinessException("Picture not found.");
        (image.FocalX, image.FocalY, image.Zoom) = Clamp(fx, fy, zoom);
        image.Alt = Clean(alt);
        if (sortOrder is int order) image.SortOrder = Math.Clamp(order, 0, 99);
        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var image = await db.ItemImages.SingleOrDefaultAsync(i => i.Id == id) ?? throw new BusinessException("Picture not found.");
        db.ItemImages.Remove(image);
        await db.SaveChangesAsync();
        await files.DeleteAsync(image.FileId, image.TenantId);
        if (Directory.Exists(CacheRoot)) foreach (var path in Directory.EnumerateFiles(CacheRoot, $"{image.Id}-*")) File.Delete(path);
    }

    private static (decimal, decimal, decimal) Clamp(decimal fx, decimal fy, decimal zoom) => (Math.Clamp(Math.Round(fx, 3), 0, 1), Math.Clamp(Math.Round(fy, 3), 0, 1), Math.Clamp(Math.Round(zoom, 2), 1, 3));
    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(150, text.Trim().Length)];

    /// <summary>The nearest allowed width at or above the one asked for, so the cache stays small.</summary>
    public static int SnapWidth(int wanted) => Widths.FirstOrDefault(w => w >= wanted, Widths[^1]);

    /// <summary>The bytes of one display version. Returns null when the picture or its file is missing.</summary>
    public async Task<(byte[] Bytes, string ContentType)?> RenderAsync(ItemImage image, int width, bool webp)
    {
        width = SnapWidth(width);
        var ext = webp ? "webp" : "jpg";
        var cached = Path.Combine(CacheRoot, $"{image.Id}-{width}-{image.FocalX:0.###}-{image.FocalY:0.###}-{image.Zoom:0.##}.{ext}");
        var type = webp ? "image/webp" : "image/jpeg";
        if (File.Exists(cached)) return (await File.ReadAllBytesAsync(cached), type);
        var file = await db.Files.AsNoTracking().IgnoreQueryFilters().SingleOrDefaultAsync(f => f.Id == image.FileId && f.TenantId == image.TenantId);
        if (file is null || !File.Exists(files.FullPath(file))) return null;
        var bytes = Render(await File.ReadAllBytesAsync(files.FullPath(file)), Ratio(image.Kind), width, (double)image.FocalX, (double)image.FocalY, (double)image.Zoom, webp);
        if (bytes is null) return null;
        Directory.CreateDirectory(CacheRoot);
        await File.WriteAllBytesAsync(cached, bytes);
        return (bytes, type);
    }

    /// <summary>The whole original, scaled down and not cropped, for the owner to reposition a crop. Never cached.</summary>
    public async Task<byte[]?> SourceAsync(ItemImage image, int width)
    {
        var file = await db.Files.AsNoTracking().IgnoreQueryFilters().SingleOrDefaultAsync(f => f.Id == image.FileId && f.TenantId == image.TenantId);
        if (file is null || !File.Exists(files.FullPath(file))) return null;
        return Render(await File.ReadAllBytesAsync(files.FullPath(file)), null, SnapWidth(width), .5, .5, 1, false);
    }

    /// <summary>Crops (when the kind has a ratio) around the focal point, scales to the width, and encodes. Never stretches.</summary>
    public static byte[]? Render(byte[] original, (int W, int H)? ratio, int width, double fx, double fy, double zoom, bool webp)
    {
        using var source = Decode(original);
        if (source is null) return null;
        SKRect crop;
        if (ratio is (int rw, int rh))
        {
            var r = (double)rw / rh;
            double cw, ch;
            if ((double)source.Width / source.Height > r) { ch = source.Height; cw = ch * r; } else { cw = source.Width; ch = cw / r; }
            (cw, ch) = (cw / Math.Max(1, zoom), ch / Math.Max(1, zoom));
            var left = Math.Clamp(fx * source.Width - cw / 2, 0, source.Width - cw);
            var top = Math.Clamp(fy * source.Height - ch / 2, 0, source.Height - ch);
            crop = new SKRect((float)left, (float)top, (float)(left + cw), (float)(top + ch));
        }
        else crop = new SKRect(0, 0, source.Width, source.Height);
        var outW = (int)Math.Min(width, Math.Max(1, crop.Width));
        // Never enlarge past the real pixels, so small uploads stay sharp rather than blurry.
        var outH = Math.Max(1, (int)Math.Round(outW * crop.Height / crop.Width));
        using var target = new SKBitmap(outW, outH, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(target))
        {
            canvas.Clear(SKColors.White);
            using var whole = SKImage.FromBitmap(source);
            canvas.DrawImage(whole, crop, new SKRect(0, 0, outW, outH), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var image = SKImage.FromBitmap(target);
        using var data = image.Encode(webp ? SKEncodedImageFormat.Webp : SKEncodedImageFormat.Jpeg, webp ? 80 : 82);
        return data?.ToArray();
    }

    /// <summary>Decodes and turns the picture upright using its camera orientation, so phone photos are not sideways.</summary>
    private static SKBitmap? Decode(byte[] bytes)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec is null) return null;
        using var raw = SKBitmap.Decode(codec);
        if (raw is null) return null;
        var origin = codec.EncodedOrigin;
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default) return raw.Copy();
        var (turn, swap) = origin switch { SKEncodedOrigin.BottomRight => (180, false), SKEncodedOrigin.RightTop => (90, true), SKEncodedOrigin.LeftBottom => (270, true), _ => (0, false) };
        if (turn == 0) return raw.Copy();
        var result = swap ? new SKBitmap(raw.Height, raw.Width) : new SKBitmap(raw.Width, raw.Height);
        using var canvas = new SKCanvas(result);
        canvas.Translate(result.Width / 2f, result.Height / 2f);
        canvas.RotateDegrees(turn);
        canvas.Translate(-raw.Width / 2f, -raw.Height / 2f);
        canvas.DrawBitmap(raw, 0, 0);
        return result;
    }
}
