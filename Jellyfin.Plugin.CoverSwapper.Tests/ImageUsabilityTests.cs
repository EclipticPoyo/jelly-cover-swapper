using Jellyfin.Plugin.CoverSwapper.Images;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using MediaBrowser.Model.Entities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ImageUsabilityTests : TempDirTests
{
    private string Png(int w, int h)
    {
        var path = Path.Combine(Dir, $"{w}x{h}.png");
        using var bmp = new SKBitmap(w, h);
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    [Theory]
    [InlineData(1920, 1080, ImageType.Backdrop, true)]
    [InlineData(1279, 720, ImageType.Backdrop, false)]
    [InlineData(1280, 1280, ImageType.Backdrop, false)]
    [InlineData(1280, 720, ImageType.Thumb, true)]
    [InlineData(600, 900, ImageType.Primary, true)]
    [InlineData(599, 900, ImageType.Primary, false)]
    [InlineData(600, 200, ImageType.Banner, true)]
    [InlineData(599, 200, ImageType.Banner, false)]
    public void Floors_ByImageType(int w, int h, ImageType type, bool usable)
        => Assert.Equal(usable, ImageUsability.IsUsable(Png(w, h), type));

    [Fact]
    public void OtherTypes_AreNotUsable()
        => Assert.False(ImageUsability.IsUsable(Png(2000, 1000), ImageType.Logo));

    [Fact]
    public void MissingFile_IsNotUsable()
        => Assert.False(ImageUsability.IsUsable(Path.Combine(Dir, "nope.png"), ImageType.Backdrop));

    [Fact]
    public void NotAnImage_IsNotUsable()
    {
        var path = Path.Combine(Dir, "x.jpg");
        File.WriteAllText(path, "this is not a jpeg");
        Assert.False(ImageUsability.IsUsable(path, ImageType.Backdrop));
        Assert.Null(ImageUsability.ReadSize(path));
    }
}
