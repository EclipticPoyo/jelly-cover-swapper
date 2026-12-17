using Jellyfin.Plugin.CoverSwapper.Selection;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ImagePickerTests
{
    private static readonly string[] Abc = { "a", "b", "c" };

    [Fact]
    public void Sequential_ReturnsAtIndexAndAdvances()
    {
        var (path, next) = ImagePicker.Pick(Abc, 1, false, null, new Random(1));
        Assert.Equal("b", path);
        Assert.Equal(2, next);
    }

    [Fact]
    public void Sequential_WrapsAround()
    {
        var (path, next) = ImagePicker.Pick(Abc, 2, false, null, new Random(1));
        Assert.Equal("c", path);
        Assert.Equal(0, next);
    }

    [Fact]
    public void IndexBeyondCount_IsWrapped()
    {
        var (path, _) = ImagePicker.Pick(Abc, 7, false, null, new Random(1));
        Assert.Equal(Abc[7 % 3], path);
    }

    [Fact]
    public void Empty_ReturnsNull()
    {
        var (path, next) = ImagePicker.Pick(Array.Empty<string>(), 5, false, null, new Random(1));
        Assert.Null(path);
        Assert.Equal(0, next);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Single_ReturnsItAlways(bool random)
    {
        var (path, _) = ImagePicker.Pick(new[] { "only" }, 0, random, "only", new Random(1));
        Assert.Equal("only", path);
    }

    [Fact]
    public void Random_NeverReturnsCurrentWhenAlternativesExist()
    {
        var rng = new Random(42);
        for (var i = 0; i < 200; i++)
        {
            var (path, _) = ImagePicker.Pick(Abc, 0, true, "b", rng);
            Assert.NotEqual("b", path);
        }
    }
}
