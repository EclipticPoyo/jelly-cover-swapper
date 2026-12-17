using Jellyfin.Plugin.CoverSwapper.Templates;
using Jellyfin.Plugin.CoverSwapper.Tests.Fixtures;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TemplateServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ts-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private TemplateService Make() => new(new TemplateStore(_dir));

    [Fact]
    public void Upload_Valid_StoresAndPreviewIsPng()
    {
        var s = Make();
        Assert.Null(s.TryUpload(TemplateFixtures.Zip()));
        Assert.True(s.HasTemplate);
        var png = s.Preview()!;
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
    }

    [Fact]
    public void Upload_Invalid_KeepsPrevious_ReturnsMessage()
    {
        var s = Make();
        Assert.Null(s.TryUpload(TemplateFixtures.Zip()));
        var msg = s.TryUpload(new MemoryStream(new byte[] { 1, 2, 3 }));
        Assert.False(string.IsNullOrWhiteSpace(msg));
        Assert.True(s.HasTemplate);
        Assert.NotNull(s.Preview());
    }

    [Fact]
    public void Upload_UnknownFont_IsRejected()
    {
        var s = Make();
        var msg = s.TryUpload(TemplateFixtures.Zip(TemplateFixtures.Json.Replace("Anton", "Comic Nope")));
        Assert.Contains("Comic Nope", msg);
        Assert.False(s.HasTemplate);
    }

    [Fact]
    public void Delete_ThenPreview_IsNull()
    {
        var s = Make();
        s.TryUpload(TemplateFixtures.Zip());
        s.Delete();
        Assert.False(s.HasTemplate);
        Assert.Null(s.Preview());
    }
}
