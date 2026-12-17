using Jellyfin.Plugin.CoverSwapper.Fonts;
using Jellyfin.Plugin.CoverSwapper.Rendering;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Templates;

/// <summary>Upload, preview and removal of the one template; the controller is a thin shell around this.</summary>
public class TemplateService
{
    private readonly TemplateStore _store;

    public TemplateService(TemplateStore store) => _store = store;

    public bool HasTemplate => _store.Exists;

    /// <summary>Stores the template; returns null on success or the message to show the user. A rejected upload leaves the stored template alone.</summary>
    public string? TryUpload(Stream zip)
    {
        try
        {
            var file = TemplateParser.Parse(zip, FontCatalog.Exists);
            _store.Save(file, zip);
            return null;
        }
        catch (TemplateException ex)
        {
            return ex.Message;
        }
    }

    public void Delete() => _store.Delete();

    /// <summary>The template drawn over grey with the name "Library Name", as PNG; null when there is no template.</summary>
    public byte[]? Preview()
    {
        var t = _store.Load();
        if (t is null)
        {
            return null;
        }

        using var below = SKBitmap.Decode(t.Below);
        using var above = SKBitmap.Decode(t.Above);
        using var bmp = new SKBitmap(t.Spec.Width, t.Spec.Height);
        using (var c = new SKCanvas(bmp))
        {
            c.Clear(new SKColor(110, 110, 120));
            c.DrawBitmap(below, 0, 0);
            TitleDrawer.Draw(c, t.Spec.Title, "Library Name");
            c.DrawBitmap(above, 0, 0);
        }

        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 90).ToArray();
    }
}
