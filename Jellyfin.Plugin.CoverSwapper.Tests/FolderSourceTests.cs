using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class FolderSourceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cs-" + Guid.NewGuid().ToString("N"));

    public FolderSourceTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private static FolderSource Make() => new(NullLogger<FolderSource>.Instance);

    private static LibrarySetting Lib(string? path) => new() { FolderPath = path, Source = SourceKind.Folder };

    [Fact]
    public void ReturnsOnlyJpgPngWebp_Sorted()
    {
        foreach (var n in new[] { "b.png", "a.jpg", "c.webp", "notes.txt", "d.gif" })
        {
            File.WriteAllText(Path.Combine(_dir, n), "x");
        }

        var result = Make().GetCandidates(Lib(_dir)).Select(Path.GetFileName).ToArray();
        Assert.Equal(new[] { "a.jpg", "b.png", "c.webp" }, result);
    }

    [Fact]
    public void MissingFolder_ReturnsEmpty_DoesNotThrow()
        => Assert.Empty(Make().GetCandidates(Lib(Path.Combine(_dir, "nope"))));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NullOrEmptyFolderPath_ReturnsEmpty(string? p)
        => Assert.Empty(Make().GetCandidates(Lib(p)));

    [Fact]
    public void ExtensionMatchIsCaseInsensitive()
    {
        File.WriteAllText(Path.Combine(_dir, "X.JPG"), "x");
        Assert.Single(Make().GetCandidates(Lib(_dir)));
    }
}
