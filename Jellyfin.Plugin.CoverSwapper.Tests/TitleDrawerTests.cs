using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Templates;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TitleDrawerTests
{
    private static TitleSpec Spec(Action<TitleSpec>? tweak = null)
    {
        var t = new TitleSpec { Font = "Anton", Size = 160, X = 960, Y = 540, Room = 1700 };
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

    private static SKRectI? Ink(SKBitmap b)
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

        return r < 0 ? null : new SKRectI(l, t, r, bt);
    }

    [Fact]
    public void DrawsInk_NearAnchor()
    {
        using var b = Render(Spec(), "Anime");
        var ink = Ink(b)!.Value;
        Assert.InRange((ink.Left + ink.Right) / 2, 900, 1020);
        Assert.InRange((ink.Top + ink.Bottom) / 2, 480, 600);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\n")]
    public void Empty_DrawsNothing(string name)
    {
        using var b = Render(Spec(), name);
        Assert.Null(Ink(b));
    }

    [Fact]
    public void LongName_StaysInsideRoom()
    {
        var name = string.Concat(Enumerable.Repeat("Anime Movies ", 10)).Trim();
        using var b = Render(Spec(t => t.Room = 800), name);
        var ink = Ink(b)!.Value;
        Assert.True(ink.Width <= 800 + 2, $"ink width {ink.Width}");
        Assert.InRange((ink.Left + ink.Right) / 2, 950, 970);
    }

    [Fact]
    public void Upper_UppercasesName()
    {
        using var a = Render(Spec(t => t.Upper = true), "anime");
        using var b = Render(Spec(), "ANIME");
        Assert.Equal(a.Bytes, b.Bytes);
    }

    [Fact]
    public void LeftAlign_StartsAtX()
    {
        using var b = Render(Spec(t => { t.Align = "left"; t.X = 200; }), "Anime");
        Assert.InRange(Ink(b)!.Value.Left, 195, 230);
    }

    [Fact]
    public void Gradient_TopAndBottomDiffer()
    {
        using var b = Render(Spec(t => { t.Fill = new FillSpec { C1 = "#ff0000", C2 = "#0000ff", Angle = 90 }; }), "Anime");
        var ink = Ink(b)!.Value;
        SKColor Opaque(int y) { for (var x = ink.Left; x <= ink.Right; x++) { if (b.GetPixel(x, y).Alpha == 255) return b.GetPixel(x, y); } return default; }
        var top = default(SKColor); var bottom = default(SKColor);
        for (var y = ink.Top; y <= ink.Bottom; y++) { top = Opaque(y); if (top.Alpha == 255) break; }
        for (var y = ink.Bottom; y >= ink.Top; y--) { bottom = Opaque(y); if (bottom.Alpha == 255) break; }
        Assert.True(top.Red > top.Blue, "top should be reddish");
        Assert.True(bottom.Blue > bottom.Red, "bottom should be bluish");
    }

    [Fact]
    public void Shadow_AddsInkBelowGlyph()
    {
        using var plain = Render(Spec(), "Anime");
        using var shadowed = Render(Spec(t => t.Shadow = new ShadowSpec { On = true, Blur = 0, Dx = 0, Dy = 30, Color = "#000000" }), "Anime");
        Assert.True(Ink(shadowed)!.Value.Bottom >= Ink(plain)!.Value.Bottom + 25);
    }

    [Fact]
    public void Outline_GrowsInk()
    {
        using var plain = Render(Spec(), "Anime");
        using var outlined = Render(Spec(t => t.Outline = new OutlineSpec { Width = 6, Color = "#000000" }), "Anime");
        Assert.True(Ink(outlined)!.Value.Width >= Ink(plain)!.Value.Width + 10);
    }

    [Fact]
    public void UnicodeName_DoesNotThrow()
    {
        using var b = Render(Spec(), "アニメ");
        Assert.NotNull(b);
    }

    [Fact]
    public void UnknownFont_DoesNotThrow()
    {
        using var b = Render(Spec(t => t.Font = "Nope"), "Anime");
        Assert.NotNull(Ink(b));
    }
}
