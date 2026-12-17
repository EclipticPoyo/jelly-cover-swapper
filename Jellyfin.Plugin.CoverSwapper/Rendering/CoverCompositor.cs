using Jellyfin.Plugin.CoverSwapper.Templates;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Rendering;

public interface ICoverCompositor
{
    void Compose(string backdropPath, TemplateFile template, string libraryName, string outPath);
}

/// <summary>Centre-crops a backdrop to the template's size, then draws below.png, the library name, and above.png over it.</summary>
public class CoverCompositor : ICoverCompositor
{
    public void Compose(string backdropPath, TemplateFile template, string libraryName, string outPath)
    {
        var w = template.Spec.Width;
        var h = template.Spec.Height;
        using var backdrop = SKBitmap.Decode(backdropPath) ?? throw new InvalidDataException($"Cannot read image {backdropPath}");
        using var below = SKBitmap.Decode(template.Below) ?? throw new InvalidDataException("Cannot read below.png");
        using var above = SKBitmap.Decode(template.Above) ?? throw new InvalidDataException("Cannot read above.png");
        using var result = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(result))
        {
            var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
            canvas.Clear(SKColors.Black);
            canvas.DrawImage(SKImage.FromBitmap(backdrop), CropRect(backdrop.Width, backdrop.Height, w, h), new SKRect(0, 0, w, h), sampling, null);
            canvas.DrawBitmap(below, 0, 0);
            TitleDrawer.Draw(canvas, template.Spec.Title, libraryName);
            canvas.DrawBitmap(above, 0, 0);
        }

        var dir = Path.GetDirectoryName(outPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        using var image = SKImage.FromBitmap(result);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var tmp = outPath + ".tmp";
        using (var fs = File.Create(tmp))
        {
            data.SaveTo(fs);
        }

        File.Move(tmp, outPath, overwrite: true);
    }

    private static SKRect CropRect(int sw, int sh, int w, int h)
    {
        var target = (float)w / h;
        if ((float)sw / sh > target)
        {
            var cw = sh * target;
            return new SKRect((sw - cw) / 2, 0, (sw + cw) / 2, sh);
        }

        var ch = sw / target;
        return new SKRect(0, (sh - ch) / 2, sw, (sh + ch) / 2);
    }
}
