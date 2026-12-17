using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Templates;

public static class TemplateParser
{
    public const long MaxZipBytes = 20L * 1024 * 1024;
    private const long MaxEntryBytes = 64L * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static TemplateFile Parse(Stream zip, Func<string, int, bool> fontExists)
    {
        if (zip.Length > MaxZipBytes)
        {
            throw new TemplateException("The template file is larger than 20 MB.");
        }

        ZipArchive archive;
        try
        {
            archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new TemplateException("That file is not a template (it is not a zip archive).");
        }

        using (archive)
        {
            var json = Read(archive, "template.json");
            var below = Read(archive, "below.png");
            var above = Read(archive, "above.png");

            TemplateSpec? spec;
            try
            {
                spec = JsonSerializer.Deserialize<TemplateSpec>(json, Json);
            }
            catch (JsonException)
            {
                throw new TemplateException("template.json is not valid.");
            }

            if (spec is null)
            {
                throw new TemplateException("template.json is empty.");
            }

            if (spec.V != 1)
            {
                throw new TemplateException($"Unsupported template version {spec.V}; this plugin reads version 1.");
            }

            if (spec.Width is < 320 or > 4096 || spec.Height is < 320 or > 4096)
            {
                throw new TemplateException("The template's width and height must each be between 320 and 4096 pixels.");
            }

            if (!fontExists(spec.Title.Font, spec.Title.Weight))
            {
                throw new TemplateException($"The font \"{spec.Title.Font}\" is not available in this plugin.");
            }

            Check(below, "below.png", spec);
            Check(above, "above.png", spec);
            return new TemplateFile(spec, below, above);
        }
    }

    private static byte[] Read(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name) ?? throw new TemplateException($"The template is missing {name}.");
        if (entry.Length > MaxEntryBytes)
        {
            throw new TemplateException($"{name} is too large.");
        }

        using var s = entry.Open();
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static void Check(byte[] png, string name, TemplateSpec spec)
    {
        using var codec = SKCodec.Create(new MemoryStream(png));
        if (codec is null)
        {
            throw new TemplateException($"{name} is not a readable image.");
        }

        if (codec.Info.Width != spec.Width || codec.Info.Height != spec.Height)
        {
            throw new TemplateException($"{name} is {codec.Info.Width}x{codec.Info.Height} but the template is {spec.Width}x{spec.Height}.");
        }
    }
}
