using System.Text;
using QRCoder;

namespace SalonMitra.Web.Infrastructure;

/// <summary>Label codes drawn as SVG, so they print sharply at any size.</summary>
public static class Barcode
{
    // Code 128: bar and space widths for symbol values 0 to 106.
    private static readonly string[] Patterns =
    ("212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 123122 123221 223211 221132 " +
     "221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 112313 132113 132311 211313 " +
     "231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 " +
     "314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 " +
     "111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 " +
     "114131 311141 411131 211412 211214 211232 2331112").Split(' ');

    /// <summary>Null when the text has characters a Code 128 B barcode cannot hold.</summary>
    public static string? Code128(string text)
    {
        if (text.Length is 0 or > 40 || text.Any(c => c < 32 || c > 126)) return null;
        var values = new List<int> { 104 };
        values.AddRange(text.Select(c => c - 32));
        values.Add(values.Select((v, i) => v * Math.Max(1, i)).Sum() % 103);
        values.Add(106);

        var path = new StringBuilder();
        var x = 10; // quiet zone
        foreach (var value in values)
        {
            var pattern = Patterns[value];
            for (var i = 0; i < pattern.Length; i++)
            {
                var width = pattern[i] - '0';
                if (i % 2 == 0) path.Append($"M{x} 0h{width}v40h-{width}z");
                x += width;
            }
        }
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {x + 10} 40\" preserveAspectRatio=\"none\" class=\"barcode\" role=\"img\" aria-label=\"Barcode\"><path d=\"{path}\" fill=\"#000\"/></svg>";
    }

    public static string Qr(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(2, "#000000", "#ffffff", true, SvgQRCode.SizingMode.ViewBoxAttribute);
    }
}
