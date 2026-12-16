using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SalonMitra.Domain.Entities;
using SalonMitra.Infrastructure.Data;

namespace SalonMitra.Infrastructure.Services;

public static class FileKinds
{
    public const string Logo = "logo", Favicon = "favicon", Gallery = "gallery", Service = "service", Product = "product",
        Employee = "employee", EmployeeDocument = "employee-doc", Customer = "customer", Ticket = "ticket", Expense = "expense", Khata = "khata", Consent = "consent", Shop = "shop";
    public static readonly string[] Public = [Logo, Favicon, Gallery, Service];
    public static readonly string[] Documents = [EmployeeDocument, Ticket, Expense];
}

/// <summary>Stores uploads outside the web root. The type is decided from the file's first bytes, never from its name.</summary>
public class FileService(AppDbContext db, IConfiguration config)
{
    public const int MaxImageBytes = 2 * 1024 * 1024, MaxDocumentBytes = 5 * 1024 * 1024, MaxKhataBytes = 12 * 1024 * 1024, MaxShopBytes = 10 * 1024 * 1024;

    private string Root => config["Storage:Path"] ?? Path.Combine(AppContext.BaseDirectory, "uploads");

    public static (string ContentType, string Extension)? Detect(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 8 && head[..8].SequenceEqual<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ("image/png", ".png");
        if (head.Length >= 3 && head[..3].SequenceEqual<byte>([0xFF, 0xD8, 0xFF])) return ("image/jpeg", ".jpg");
        if (head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8)) return ("image/webp", ".webp");
        if (head.Length >= 4 && head[..4].SequenceEqual<byte>([0, 0, 1, 0])) return ("image/x-icon", ".ico");
        if (head.Length >= 5 && head[..5].SequenceEqual("%PDF-"u8)) return ("application/pdf", ".pdf");
        return null;
    }

    public async Task<StoredFile> SaveAsync(int? tenantId, string kind, int? ownerId, string name, Stream content, int? storageLimitMb = null)
    {
        var documents = FileKinds.Documents.Contains(kind);
        var max = kind == FileKinds.Khata ? MaxKhataBytes : kind == FileKinds.Shop ? MaxShopBytes : documents ? MaxDocumentBytes : MaxImageBytes;
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > max) throw new BusinessException($"The file must be {max / 1024 / 1024} MB or smaller.");
        }
        var bytes = buffer.ToArray();
        var type = Detect(bytes) ?? throw new BusinessException(documents ? "Upload a PDF, PNG, JPG or WEBP file." : "Upload a PNG, JPG, WEBP or ICO image.");
        if (!documents && type.ContentType == "application/pdf") throw new BusinessException("Upload an image, not a PDF.");

        if (storageLimitMb is int limit && tenantId is int tenant
            && await db.Files.Where(f => f.TenantId == tenant).SumAsync(f => f.Size) + bytes.Length > limit * 1024L * 1024L)
            throw new BusinessException($"Your plan allows {limit} MB of files. Delete some or upgrade the plan.");

        // Shop pictures keep the original exactly as uploaded; smaller display versions are cut from it when a page asks for them.
        if (kind != FileKinds.Shop) bytes = Shrink(bytes, type.ContentType, kind == FileKinds.Logo ? 600 : kind == FileKinds.Khata ? 2600 : 1600);
        var file = new StoredFile
        {
            TenantId = tenantId, Kind = kind, OwnerId = ownerId, ContentType = type.ContentType, Size = bytes.Length,
            Name = Path.GetFileName(name) is { Length: > 0 and <= 150 } safe ? safe : "file" + type.Extension,
            StorageName = $"{tenantId ?? 0}/{Guid.NewGuid():N}{type.Extension}", IsPublic = FileKinds.Public.Contains(kind)
        };
        var path = FullPath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes);
        db.Files.Add(file);
        await db.SaveChangesAsync();
        return file;
    }

    /// <summary>
    /// Makes big photos smaller so pages load fast and storage lasts. An image that cannot be read is stored as it came,
    /// because its type was already confirmed from its first bytes.
    /// </summary>
    public static byte[] Shrink(byte[] bytes, string contentType, int maxSide)
    {
        if (contentType is not ("image/png" or "image/jpeg" or "image/webp")) return bytes;
        try
        {
            using var source = SkiaSharp.SKBitmap.Decode(bytes);
            if (source is null || Math.Max(source.Width, source.Height) <= maxSide) return bytes;
            var scale = (double)maxSide / Math.Max(source.Width, source.Height);
            using var small = source.Resize(new SkiaSharp.SKImageInfo((int)Math.Max(1, source.Width * scale), (int)Math.Max(1, source.Height * scale)), new SkiaSharp.SKSamplingOptions(SkiaSharp.SKFilterMode.Linear, SkiaSharp.SKMipmapMode.Linear));
            if (small is null) return bytes;
            var format = contentType switch { "image/png" => SkiaSharp.SKEncodedImageFormat.Png, "image/webp" => SkiaSharp.SKEncodedImageFormat.Webp, _ => SkiaSharp.SKEncodedImageFormat.Jpeg };
            using var data = SkiaSharp.SKImage.FromBitmap(small).Encode(format, 82);
            return data is null || data.Size >= bytes.Length ? bytes : data.ToArray();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or DllNotFoundException) { return bytes; }
    }

    public string FullPath(StoredFile file) => Path.Combine(Root, file.StorageName.Replace('/', Path.DirectorySeparatorChar));

    public async Task DeleteAsync(int id, int? tenantId)
    {
        var file = await db.Files.SingleOrDefaultAsync(f => f.Id == id && f.TenantId == tenantId)
            ?? throw new BusinessException("File not found.");
        db.Files.Remove(file);
        await db.SaveChangesAsync();
        if (File.Exists(FullPath(file))) File.Delete(FullPath(file));
    }
}
