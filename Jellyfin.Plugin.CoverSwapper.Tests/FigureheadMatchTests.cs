using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Templates;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

/// <summary>Figurehead (Fabric) places a title by fixed fractions of its size, whatever the font; the plugin must land on the same pixels.</summary>
public class FigureheadMatchTests
{
    private static TitleSpec Spec(Action<TitleSpec>? tweak = null)
    {
        var t = new TitleSpec { Font = "Anton", Size = 200, X = 960, Y = 540, Room = 100000 };
        tweak?.Invoke(t);
        return t;
    }

    private static SKBitmap Render(TitleSpec spec, string name)
    {
        var bmp = new SKBitmap(1920, 1080);
        using var c = new SKCanvas(bmp);
        TitleDrawer.Draw(c, spec, name);
        return bmp;
    }

    private static SKRectI Ink(SKBitmap b)
    {
        int l = int.MaxValue, t = int.MaxValue, r = -1, bt = -1;
        for (var y = 0; y < b.Height; y++)
        {
            for (var x = 0; x < b.Width; x++)
            {
                if (b.GetPixel(x, y).Alpha == 0) continue;
                l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); bt = Math.Max(bt, y);
            }
        }

        return new SKRectI(l, t, r, bt);
    }

    [Theory]
    [InlineData("Anton")]
    [InlineData("Oswald")]
    [InlineData("Poppins")]
    [InlineData("Inter")]
    [InlineData("Cinzel")]
    public void Baseline_IsThirtyOnePointFourPercentOfSizeBelowY_ForEveryFont(string font)
    {
        using var b = Render(Spec(t => t.Font = font), "H");
        // Figurehead: baseline = y + 0.31415 * size = 602.8
        Assert.InRange(Ink(b).Bottom, 600, 605);
    }

    [Fact]
    public void CentredTitle_IgnoresTheSpacingAfterTheLastLetter()
    {
        using var b = Render(Spec(t => t.Spacing = 100), "HH");
        var ink = Ink(b);
        Assert.InRange((ink.Left + ink.Right) / 2, 954, 966);
    }

    [Fact]
    public void RightAligned_EndsAtX()
    {
        using var b = Render(Spec(t => { t.Align = "right"; t.X = 1500; }), "HH");
        Assert.InRange(Ink(b).Right, 1470, 1500);
    }

    [Fact]
    public void TooWide_ShrinksByExactlyRoomOverWidth_SoInkIsRoughlyRoomWide()
    {
        const string name = "Anime Movies Anime";
        int full;
        using (var a = Render(Spec(), name)) { full = Ink(a).Width; }
        using var b = Render(Spec(t => t.Room = full / 2), name);
        Assert.InRange(Ink(b).Width, full / 2 - 4, full / 2 + 4);
    }

    [Fact]
    public void Gradient_RunsOverFigureheadsBox_NotTheFontsOwnMetrics()
    {
        // Figurehead's box is 1.13 x size tall and centred on y. White at the top to black at the bottom: 70px above y is 19% down it.
        using var b = Render(Spec(t => t.Fill = new FillSpec { C1 = "#ffffff", C2 = "#000000", Angle = 90 }), "H");
        var ink = Ink(b);
        var row = 540 - 70;
        var px = default(SKColor);
        for (var x = ink.Left; x <= ink.Right; x++) { if (b.GetPixel(x, row).Alpha == 255) { px = b.GetPixel(x, row); break; } }
        Assert.Equal(255, px.Alpha);
        Assert.InRange(px.Red, 197, 216);
    }
}
