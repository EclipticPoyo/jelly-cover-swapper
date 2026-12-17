using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Templates;
using Jellyfin.Plugin.CoverSwapper.Tests.Fixtures;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class CoverCompositorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cc-" + Guid.NewGuid().ToString("N"));

    public CoverCompositorTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private static TemplateFile Template(byte[]? below = null, byte[]? above = null) => new(
        new TemplateSpec { V = 1, Width = 640, Height = 360, Title = new TitleSpec { Font = "Anton", Size = 120, X = 320, Y = 180, Room = 500 } },
        below ?? TemplateFixtures.Png(640, 360),
        above ?? TemplateFixtures.Png(640, 360));

    private string Backdrop(int w, int h, Action<SKCanvas>? paint = null)
    {
        var path = Path.Combine(_dir, $"bd-{w}x{h}.png");
        using var bmp = new SKBitmap(w, h);
        using (var c = new SKCanvas(bmp)) { c.Clear(SKColors.Blue); paint?.Invoke(c); }
        using var img = SKImage.FromBitmap(bmp);
        File.WriteAllBytes(path, img.Encode(SKEncodedImageFormat.Png, 100).ToArray());
        return path;
    }

    private SKBitmap Compose(string backdrop, TemplateFile t, string name = "Anime")
    {
        var outPath = Path.Combine(_dir, "out.png");
        new CoverCompositor().Compose(backdrop, t, name, outPath);
        return SKBitmap.Decode(outPath);
    }

    [Fact]
    public void Output_HasTemplateSize()
    {
        using var o = Compose(Backdrop(800, 800), Template());
        Assert.Equal((640, 360), (o.Width, o.Height));
    }

    [Fact]
    public void WideBackdrop_IsCentreCropped()
    {
        // 3000x1000: left 1500 red, right 1500 blue. The 16:9 centre crop (x 1000..2000) splits red/blue down the middle.
        var bd = Backdrop(3000, 1000, c => { using var p = new SKPaint { Color = SKColors.Red }; c.DrawRect(0, 0, 1500, 1000, p); });
        using var o = Compose(bd, Template(), "");
        Assert.True(o.GetPixel(10, 180).Red > 200 && o.GetPixel(10, 180).Blue < 50);
        Assert.True(o.GetPixel(630, 180).Blue > 200 && o.GetPixel(630, 180).Red < 50);
    }

    [Fact]
    public void TallBackdrop_IsCentreCropped()
    {
        var bd = Backdrop(1000, 3000, c => { using var p = new SKPaint { Color = SKColors.Red }; c.DrawRect(0, 0, 1000, 1500, p); });
        using var o = Compose(bd, Template(), "");
        Assert.True(o.GetPixel(320, 5).Red > 200 && o.GetPixel(320, 5).Blue < 50);
        Assert.True(o.GetPixel(320, 355).Blue > 200 && o.GetPixel(320, 355).Red < 50);
    }

    [Fact]
    public void BelowDrawnOverBackdrop_AboveDrawnOverTitle()
    {
        var below = TemplateFixtures.Png(640, 360, SKColors.Green);
        using (var o = Compose(Backdrop(800, 450), Template(below: below), "Anime"))
        {
            Assert.Equal(128, o.GetPixel(2, 2).Green); // below covers the blue backdrop
            Assert.True(o.GetPixel(2, 2).Blue < 10);
        }

        var above = TemplateFixtures.Png(640, 360, SKColors.Red);
        using var o2 = Compose(Backdrop(800, 450), Template(below: below, above: above), "Anime");
        Assert.True(o2.GetPixel(320, 180).Red > 250 && o2.GetPixel(320, 180).Green < 10);
    }

    [Fact]
    public void TitleIsDrawnBetweenBelowAndAbove()
    {
        using var o = Compose(Backdrop(800, 450), Template(), "Anime");
        var white = false;
        for (var x = 150; x < 500 && !white; x++) { for (var y = 100; y < 260; y++) { if (o.GetPixel(x, y) == SKColors.White) { white = true; break; } } }
        Assert.True(white);
    }

    [Fact]
    public void MissingBackdrop_Throws() =>
        Assert.ThrowsAny<Exception>(() => new CoverCompositor().Compose(Path.Combine(_dir, "nope.png"), Template(), "x", Path.Combine(_dir, "o.png")));
}
