using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace SalonMitra.Infrastructure.Services;

/// <summary>What a reader got from a page image. Available is false when no reading was possible, and Message says why.</summary>
public record ReadResult(bool Available, string Engine, string Text, int Confidence, string? Message);

/// <summary>Reads the text on a photographed or scanned khata page.</summary>
public interface IKhataReader
{
    Task<ReadResult> ReadAsync(byte[] image, CancellationToken cancel = default);
}

/// <summary>
/// Free, local reading with Tesseract. Nothing leaves the server. It needs the language files (eng, hin, mar
/// .traineddata) in the folder named by Ocr:TessDataPath; without them it says so and the page can still be typed in.
/// </summary>
public class TesseractKhataReader(IConfiguration config, ILogger<TesseractKhataReader> log) : IKhataReader
{
    public string DataPath => config["Ocr:TessDataPath"] is { Length: > 0 } p ? p : Path.Combine(AppContext.BaseDirectory, "tessdata");

    public string[] InstalledLanguages() => new[] { "eng", "mar", "hin" }.Where(l => File.Exists(Path.Combine(DataPath, l + ".traineddata"))).ToArray();

    public Task<ReadResult> ReadAsync(byte[] image, CancellationToken cancel = default)
    {
        var languages = InstalledLanguages();
        if (languages.Length == 0)
            return Task.FromResult(new ReadResult(false, "Tesseract", "", 0, $"The reading engine has no language files yet. Put eng.traineddata, mar.traineddata and hin.traineddata in {DataPath}, then upload again. You can type the page in by hand meanwhile."));
        return Task.Run(() =>
        {
            try
            {
                var clean = ImagePrep.Clean(image);
                using var engine = new Tesseract.TesseractEngine(DataPath, string.Join("+", languages), Tesseract.EngineMode.LstmOnly);
                using var pix = Tesseract.Pix.LoadFromMemory(clean);
                using var page = engine.Process(pix, Tesseract.PageSegMode.Auto);
                return new ReadResult(true, "Tesseract " + string.Join("+", languages), page.GetText() ?? "", (int)Math.Round(page.GetMeanConfidence() * 100), null);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Reading a khata page failed");
                return new ReadResult(false, "Tesseract", "", 0, "The page could not be read (" + ex.GetType().Name + "). Type it in by hand, or try a clearer, straighter photo.");
            }
        }, cancel);
    }
}

/// <summary>Makes a phone photo easier to read: grey, even lighting, black on white, large enough.</summary>
public static class ImagePrep
{
    public static byte[] Clean(byte[] bytes)
    {
        using var source = SKBitmap.Decode(bytes) ?? throw new InvalidDataException("Not an image.");
        var longest = Math.Max(source.Width, source.Height);
        var scale = longest < 1800 ? 1800f / longest : longest > 3000 ? 3000f / longest : 1f;
        var width = Math.Max(1, (int)(source.Width * scale));
        var height = Math.Max(1, (int)(source.Height * scale));
        using var resized = source.Resize(new SKImageInfo(width, height, SKColorType.Rgba8888), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)) ?? source.Copy();
        var gray = new byte[width * height];
        var pixels = resized.Pixels;
        for (var i = 0; i < gray.Length; i++) gray[i] = (byte)((pixels[i].Red * 299 + pixels[i].Green * 587 + pixels[i].Blue * 114) / 1000);
        var binary = Binarise(gray, width, height);
        using var output = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        var colours = new SKColor[width * height];
        for (var i = 0; i < colours.Length; i++) colours[i] = binary[i] ? SKColors.Black : SKColors.White;
        output.Pixels = colours;
        using var image = SKImage.FromBitmap(output);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>Compares each pixel with the average of its neighbourhood, so shadows and uneven light do not matter. True is ink.</summary>
    public static bool[] Binarise(byte[] gray, int width, int height)
    {
        var integral = new long[(width + 1) * (height + 1)];
        for (var y = 0; y < height; y++)
        {
            long row = 0;
            for (var x = 0; x < width; x++)
            {
                row += gray[y * width + x];
                integral[(y + 1) * (width + 1) + x + 1] = integral[y * (width + 1) + x + 1] + row;
            }
        }
        var radius = Math.Max(12, Math.Min(width, height) / 40);
        var result = new bool[gray.Length];
        for (var y = 0; y < height; y++)
        {
            var y0 = Math.Max(0, y - radius); var y1 = Math.Min(height, y + radius + 1);
            for (var x = 0; x < width; x++)
            {
                var x0 = Math.Max(0, x - radius); var x1 = Math.Min(width, x + radius + 1);
                var sum = integral[y1 * (width + 1) + x1] - integral[y0 * (width + 1) + x1] - integral[y1 * (width + 1) + x0] + integral[y0 * (width + 1) + x0];
                var mean = sum / ((long)(x1 - x0) * (y1 - y0));
                result[y * width + x] = gray[y * width + x] < mean * 0.86;
            }
        }
        return result;
    }
}
