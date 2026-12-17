using MediaBrowser.Model.Entities;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Images;

/// <summary>Whether an image is big and shaped well enough to be a cover, judged from its header without decoding it.</summary>
public static class ImageUsability
{
    public const int MinWideWidth = 1280;
    public const int MinTallWidth = 600;

    public static (int Width, int Height)? ReadSize(string path)
    {
        try
        {
            using var codec = SKCodec.Create(path);
            return codec is null ? null : (codec.Info.Width, codec.Info.Height);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    public static bool IsUsable(string path, ImageType type)
    {
        if (type is not (ImageType.Backdrop or ImageType.Thumb or ImageType.Primary or ImageType.Banner) || !File.Exists(path))
        {
            return false;
        }

        if (ReadSize(path) is not { } size)
        {
            return false;
        }

        return type is ImageType.Backdrop or ImageType.Thumb
            ? size.Width >= MinWideWidth && size.Width > size.Height
            : size.Width >= MinTallWidth;
    }
}
