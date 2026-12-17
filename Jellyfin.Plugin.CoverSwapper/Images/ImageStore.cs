using System.IO.Compression;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Images;

/// <summary>Per-library uploaded cover images, kept under &lt;plugin data&gt;/covers/&lt;libraryId&gt;/ with server-generated names.</summary>
public class ImageStore
{
    public const long MaxImageBytes = 20L * 1024 * 1024;
    public const long MaxZipBytes = 100L * 1024 * 1024;
    public const int MaxZipEntries = 200;
    public const int MaxImagesPerLibrary = 200;

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly string _root;
    private readonly ILogger<ImageStore>? _logger;

    public ImageStore(string dataFolder, ILogger<ImageStore>? logger = null)
    {
        _root = Path.Combine(dataFolder, "covers");
        _logger = logger;
    }

    public string LibraryDir(Guid libraryId) => Path.Combine(_root, libraryId.ToString("N"));

    /// <summary>Full paths of the library's images, in upload order.</summary>
    public IReadOnlyList<string> List(Guid libraryId)
    {
        var dir = LibraryDir(libraryId);
        try
        {
            if (!Directory.Exists(dir))
            {
                return Array.Empty<string>();
            }

            return Directory.EnumerateFiles(dir)
                .Where(f => Extensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger?.LogWarning(ex, "Cannot read uploaded images for library {Library}", libraryId);
            return Array.Empty<string>();
        }
    }

    /// <summary>Resolves a requested name against the directory listing only; null when it is not one of the library's images.</summary>
    public string? Resolve(Guid libraryId, string name)
        => List(libraryId).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.Ordinal));

    public bool Delete(Guid libraryId, string name)
    {
        var path = Resolve(libraryId, name);
        if (path is null)
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    /// <summary>Stores an upload: a zip is unpacked, anything else is one image. Returns the number added, or an error message.</summary>
    public (int Added, string? Error) Add(Guid libraryId, Stream body)
    {
        if (body.Length > MaxZipBytes)
        {
            return (0, "The file is larger than 100 MB.");
        }

        body.Position = 0;
        var magic = new byte[2];
        var isZip = body.Read(magic, 0, 2) == 2 && magic[0] == (byte)'P' && magic[1] == (byte)'K';
        body.Position = 0;

        if (!isZip)
        {
            if (body.Length > MaxImageBytes)
            {
                return (0, "The image is larger than 20 MB.");
            }

            if (List(libraryId).Count >= MaxImagesPerLibrary)
            {
                return (0, $"A library can hold at most {MaxImagesPerLibrary} images.");
            }

            var ext = DetectExtension(body);
            return ext is null ? (0, "That file is not a readable jpg, png or webp image.") : (SaveStream(libraryId, body, ext), null);
        }

        try
        {
            using var zip = new ZipArchive(body, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count > MaxZipEntries)
            {
                return (0, $"The zip has more than {MaxZipEntries} entries.");
            }

            var added = 0;
            var count = List(libraryId).Count;
            foreach (var entry in zip.Entries)
            {
                if (entry.Length == 0 || entry.Length > MaxImageBytes || entry.FullName.EndsWith('/') || !Extensions.Contains(Path.GetExtension(entry.Name)))
                {
                    continue;
                }

                if (count >= MaxImagesPerLibrary)
                {
                    return (added, $"Stopped at the limit of {MaxImagesPerLibrary} images.");
                }

                using var ms = new MemoryStream();
                using (var es = entry.Open())
                {
                    es.CopyTo(ms);
                }

                var ext = DetectExtension(ms);
                if (ext is null)
                {
                    continue;
                }

                SaveStream(libraryId, ms, ext);
                added++;
                count++;
            }

            return added == 0 ? (0, "The zip contains no readable jpg, png or webp images.") : (added, null);
        }
        catch (InvalidDataException)
        {
            return (0, "That zip file is damaged.");
        }
    }

    /// <summary>Copies a legacy folder's images in; never touches the source. Returns how many were copied.</summary>
    public int ImportFolder(Guid libraryId, string folder)
    {
        var n = 0;
        foreach (var f in Directory.EnumerateFiles(folder).Where(f => Extensions.Contains(Path.GetExtension(f))).OrderBy(f => f, StringComparer.Ordinal))
        {
            if (List(libraryId).Count >= MaxImagesPerLibrary)
            {
                break;
            }

            var dir = LibraryDir(libraryId);
            Directory.CreateDirectory(dir);
            File.Copy(f, UniquePath(dir, Path.GetExtension(f).ToLowerInvariant()));
            n++;
        }

        return n;
    }

    /// <summary>Copies each library's legacy FolderPath images into its uploads and clears the path. A folder that cannot be read is logged and left alone. Returns true when the config changed.</summary>
    public bool MigrateLegacyFolders(Configuration.PluginConfiguration cfg)
    {
        var changed = false;
        foreach (var lib in cfg.Libraries.Where(l => !string.IsNullOrWhiteSpace(l.FolderPath)))
        {
            try
            {
                var n = ImportFolder(lib.LibraryId, lib.FolderPath!);
                _logger?.LogInformation("Copied {Count} image(s) from {Path} into the uploads of library {Library}", n, lib.FolderPath, lib.LibraryId);
                lib.FolderPath = null;
                changed = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger?.LogWarning(ex, "Cannot migrate image folder {Path}; keeping it as is", lib.FolderPath);
            }
        }

        return changed;
    }

    /// <summary>A small JPEG thumbnail, or null when the image is missing or unreadable.</summary>
    public byte[]? Thumb(Guid libraryId, string name)
    {
        var path = Resolve(libraryId, name);
        if (path is null)
        {
            return null;
        }

        using var bmp = SKBitmap.Decode(path);
        if (bmp is null)
        {
            return null;
        }

        var scale = Math.Min(1f, 240f / Math.Max(bmp.Width, bmp.Height));
        using var small = bmp.Resize(new SKImageInfo(Math.Max(1, (int)(bmp.Width * scale)), Math.Max(1, (int)(bmp.Height * scale))), new SKSamplingOptions(SKCubicResampler.Mitchell));
        using var img = SKImage.FromBitmap(small ?? bmp);
        return img.Encode(SKEncodedImageFormat.Jpeg, 80).ToArray();
    }

    // The extension for what the bytes actually are (not what the upload claimed); null unless SKCodec can read it as jpg/png/webp.
    private static string? DetectExtension(Stream s)
    {
        s.Position = 0;
        using var data = SKData.Create(s);
        s.Position = 0;
        using var codec = data is null ? null : SKCodec.Create(data);
        return codec?.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ".jpg",
            SKEncodedImageFormat.Png => ".png",
            SKEncodedImageFormat.Webp => ".webp",
            _ => null,
        };
    }

    private int SaveStream(Guid libraryId, Stream s, string ext)
    {
        var dir = LibraryDir(libraryId);
        Directory.CreateDirectory(dir);
        s.Position = 0;
        using (var fs = File.Create(UniquePath(dir, ext)))
        {
            s.CopyTo(fs);
        }

        return 1;
    }

    private static string UniquePath(string dir, string ext)
        => Path.Combine(dir, $"{DateTime.UtcNow.Ticks:D19}-{Guid.NewGuid().ToString("N")[..8]}{ext}");
}
