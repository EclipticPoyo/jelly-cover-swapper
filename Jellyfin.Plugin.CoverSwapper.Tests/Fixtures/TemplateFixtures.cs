using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Tests.Fixtures;

public static class TemplateFixtures
{
    public const string Json = """
        { "v": 1, "width": 1920, "height": 1080,
          "title": { "font": "Anton", "weight": 400, "size": 160, "x": 960, "y": 540, "angle": 0,
            "align": "center", "spacing": 0, "upper": false, "room": 1700,
            "fill": { "c1": "#ffffff", "c2": "#3b82f6", "angle": 90, "stops": [] },
            "outline": { "width": 4, "color": "#000000" },
            "shadow": { "on": true, "blur": 12, "dx": 0, "dy": 6, "color": "#000000" },
            "glow": { "blur": 20, "color": "#7c6cff" } } }
        """;

    public static byte[] Png(int w, int h, SKColor? color = null)
    {
        using var bmp = new SKBitmap(w, h);
        bmp.Erase(color ?? SKColors.Transparent);
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    public static MemoryStream Zip(string? json = Json, byte[]? below = null, byte[]? above = null, bool skipJson = false, bool skipBelow = false, bool skipAbove = false)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string n, byte[] b) { using var s = z.CreateEntry(n).Open(); s.Write(b); }
            if (!skipJson) Add("template.json", System.Text.Encoding.UTF8.GetBytes(json ?? Json));
            if (!skipBelow) Add("below.png", below ?? Png(1920, 1080));
            if (!skipAbove) Add("above.png", above ?? Png(1920, 1080));
        }
        ms.Position = 0;
        return ms;
    }

    public static string WithSize(int w, int h) => Json.Replace("\"width\": 1920", $"\"width\": {w}").Replace("\"height\": 1080", $"\"height\": {h}");
}
