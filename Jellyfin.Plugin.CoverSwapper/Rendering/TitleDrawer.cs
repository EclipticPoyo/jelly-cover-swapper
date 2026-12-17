using Jellyfin.Plugin.CoverSwapper.Fonts;
using Jellyfin.Plugin.CoverSwapper.Templates;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Rendering;

/// <summary>Draws a library's name in the style a template's title describes, following Figurehead's text rendering.</summary>
public static class TitleDrawer
{
    private const float MinSize = 8;

    public static void Draw(SKCanvas canvas, TitleSpec t, string libraryName)
    {
        var text = (libraryName ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (t.Upper)
        {
            text = text.ToUpperInvariant();
        }

        if (text.Length == 0)
        {
            return;
        }

        var runes = text.EnumerateRunes().Select(r => r.Value).ToArray();
        using var primary = FontCatalog.TryGet(t.Font, t.Weight) ?? SKTypeface.Default;
        var fallbacks = new Dictionary<int, SKTypeface>();
        try
        {
            var (size, spacing) = Fit(runes, primary, fallbacks, t);
            var glyphs = Layout(runes, primary, fallbacks, size, spacing, out var width);
            using var metricsFont = new SKFont(primary, size);
            var m = metricsFont.Metrics;
            var lineH = m.Descent - m.Ascent;
            var left = string.Equals(t.Align, "left", StringComparison.OrdinalIgnoreCase) ? t.X : t.X - width / 2;
            var baseline = t.Y - lineH / 2 - m.Ascent;

            canvas.Save();
            canvas.Translate(t.X, t.Y);
            canvas.RotateDegrees(t.Angle);
            canvas.Translate(-t.X, -t.Y);
            try
            {
                using var fill = FillPaint(t.Fill, left, baseline + m.Ascent, width, lineH);
                if (t.Glow.Blur > 0)
                {
                    using var glowFilter = SKImageFilter.CreateDropShadow(0, 0, t.Glow.Blur / 2, t.Glow.Blur / 2, Color(t.Glow.Color, SKColors.White));
                    Pass(canvas, glyphs, left, baseline, t, fill, glowFilter);
                }

                using var shadowFilter = t.Shadow.On
                    ? SKImageFilter.CreateDropShadow(t.Shadow.Dx, t.Shadow.Dy, t.Shadow.Blur / 2, t.Shadow.Blur / 2, Color(t.Shadow.Color, SKColors.Black))
                    : null;
                Pass(canvas, glyphs, left, baseline, t, fill, shadowFilter);
            }
            finally
            {
                canvas.Restore();
                foreach (var g in glyphs)
                {
                    g.Font.Dispose();
                }
            }
        }
        finally
        {
            foreach (var f in fallbacks.Values)
            {
                f.Dispose();
            }
        }
    }

    private sealed record Glyph(string Text, SKFont Font, float X);

    private static (float Size, float Spacing) Fit(int[] runes, SKTypeface primary, Dictionary<int, SKTypeface> fb, TitleSpec t)
    {
        var size = Math.Max(MinSize, t.Size);
        var spacing = t.Spacing;
        for (var i = 0; i < 8; i++)
        {
            var glyphs = Layout(runes, primary, fb, size, spacing, out var w);
            foreach (var g in glyphs)
            {
                g.Font.Dispose();
            }

            if (w <= t.Room || size <= MinSize)
            {
                break;
            }

            var k = Math.Min(0.99f, t.Room / w);
            spacing *= Math.Max(k, MinSize / size);
            size = Math.Max(MinSize, size * k);
        }

        return (size, spacing);
    }

    private static List<Glyph> Layout(int[] runes, SKTypeface primary, Dictionary<int, SKTypeface> fb, float size, float spacing, out float width)
    {
        var list = new List<Glyph>(runes.Length);
        var x = 0f;
        foreach (var cp in runes)
        {
            var face = primary;
            if (!primary.ContainsGlyph(cp) && !char.IsWhiteSpace((char)Math.Min(cp, char.MaxValue)))
            {
                if (!fb.TryGetValue(cp, out var alt))
                {
                    alt = FontCatalog.Fallback(char.ConvertFromUtf32(cp));
                    fb[cp] = alt;
                }

                face = alt;
            }

            var font = new SKFont(face, size) { Edging = SKFontEdging.SubpixelAntialias };
            var s = char.ConvertFromUtf32(cp);
            list.Add(new Glyph(s, font, x));
            x += font.MeasureText(s) + spacing;
        }

        width = x;
        return list;
    }

    private static void Pass(SKCanvas canvas, List<Glyph> glyphs, float left, float baseline, TitleSpec t, SKPaint fill, SKImageFilter? filter)
    {
        if (t.Outline.Width > 0)
        {
            using var stroke = new SKPaint
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = t.Outline.Width * 2,
                StrokeJoin = SKStrokeJoin.Round,
                Color = Color(t.Outline.Color, SKColors.Black),
                ImageFilter = filter,
            };
            foreach (var g in glyphs)
            {
                canvas.DrawText(g.Text, left + g.X, baseline, g.Font, stroke);
            }
        }

        fill.ImageFilter = filter;
        foreach (var g in glyphs)
        {
            canvas.DrawText(g.Text, left + g.X, baseline, g.Font, fill);
        }

        fill.ImageFilter = null;
    }

    private static SKPaint FillPaint(FillSpec f, float left, float top, float w, float h)
    {
        var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill, Color = Color(f.C1, SKColors.White) };
        var stops = f.Stops.Count >= 2
            ? f.Stops.Select(s => (s.At, Color(s.Color, SKColors.White))).ToList()
            : f.C2 is null ? null : new List<(float, SKColor)> { (0, Color(f.C1, SKColors.White)), (1, Color(f.C2, SKColors.White)) };
        if (stops is null)
        {
            return paint;
        }

        var r = f.Angle * MathF.PI / 180;
        float cx = MathF.Cos(r), cy = MathF.Sin(r);
        var half = (MathF.Abs(w * cx) + MathF.Abs(h * cy)) / 2;
        float mx = left + w / 2, my = top + h / 2;
        paint.Shader = SKShader.CreateLinearGradient(
            new SKPoint(mx - cx * half, my - cy * half),
            new SKPoint(mx + cx * half, my + cy * half),
            stops.Select(s => s.Item2).ToArray(),
            stops.Select(s => Math.Clamp(s.Item1, 0f, 1f)).ToArray(),
            SKShaderTileMode.Clamp);
        return paint;
    }

    // CSS writes 8-digit hex as #rrggbbaa; Skia reads #aarrggbb.
    private static SKColor Color(string? css, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(css))
        {
            return fallback;
        }

        var c = css.Trim();
        if (c.Length == 9 && c[0] == '#')
        {
            c = "#" + c[7..9] + c[1..7];
        }

        return SKColor.TryParse(c, out var col) ? col : fallback;
    }
}
