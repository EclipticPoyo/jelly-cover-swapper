using Jellyfin.Plugin.CoverSwapper.Templates;
using Jellyfin.Plugin.CoverSwapper.Tests.Fixtures;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TemplateParserTests
{
    private static bool Any(string f, int w) => true;

    [Fact]
    public void Valid_Parses_ToExpectedSpec()
    {
        var t = TemplateParser.Parse(TemplateFixtures.Zip(), Any);
        Assert.Equal(1920, t.Spec.Width);
        Assert.Equal("Anton", t.Spec.Title.Font);
        Assert.Equal(160, t.Spec.Title.Size);
        Assert.Equal("#3b82f6", t.Spec.Title.Fill.C2);
        Assert.Equal(4, t.Spec.Title.Outline.Width);
        Assert.True(t.Spec.Title.Shadow.On);
        Assert.NotEmpty(t.Below);
        Assert.NotEmpty(t.Above);
    }

    [Fact]
    public void NotAZip_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(new MemoryStream(new byte[] { 1, 2, 3, 4 }), Any));

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void MissingEntry_Throws(bool json, bool below, bool above) =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(TemplateFixtures.Zip(skipJson: json, skipBelow: below, skipAbove: above), Any));

    [Fact]
    public void PngSizeMismatch_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(TemplateFixtures.Zip(below: TemplateFixtures.Png(100, 100)), Any));

    [Theory]
    [InlineData(319, 1080)]
    [InlineData(1920, 319)]
    [InlineData(4097, 1080)]
    [InlineData(1920, 4097)]
    public void DimensionsOutOfRange_Throws(int w, int h) =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(
            TemplateFixtures.Zip(TemplateFixtures.WithSize(w, h), TemplateFixtures.Png(w, h), TemplateFixtures.Png(w, h)), Any));

    [Fact]
    public void UnknownFont_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(TemplateFixtures.Zip(), (f, w) => false));

    [Fact]
    public void OversizeZip_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(new MemoryStream(new byte[20 * 1024 * 1024 + 1]), Any));

    [Fact]
    public void UnsupportedVersion_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(TemplateFixtures.Zip(TemplateFixtures.Json.Replace("\"v\": 1", "\"v\": 2")), Any));

    [Fact]
    public void BadJson_Throws() =>
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(TemplateFixtures.Zip("{ nope"), Any));
}

public class TemplateStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cs-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void Store_SaveThenLoad_RoundTrips()
    {
        var store = new TemplateStore(_dir);
        Assert.False(store.Exists);
        var zip = TemplateFixtures.Zip();
        store.Save(TemplateParser.Parse(zip, (f, w) => true), zip);
        Assert.True(store.Exists);
        Assert.Equal("Anton", store.Load()!.Spec.Title.Font);
    }

    [Fact]
    public void Store_FailedParse_KeepsExistingTemplate()
    {
        var store = new TemplateStore(_dir);
        var zip = TemplateFixtures.Zip();
        store.Save(TemplateParser.Parse(zip, (f, w) => true), zip);
        Assert.Throws<TemplateException>(() => TemplateParser.Parse(new MemoryStream(new byte[] { 1 }), (f, w) => true));
        Assert.Equal(1920, store.Load()!.Spec.Width);
    }

    [Fact]
    public void Store_Delete_RemovesIt()
    {
        var store = new TemplateStore(_dir);
        var zip = TemplateFixtures.Zip();
        store.Save(TemplateParser.Parse(zip, (f, w) => true), zip);
        store.Delete();
        Assert.False(store.Exists);
        Assert.Null(store.Load());
    }

    [Fact]
    public void Store_Load_WhenFileCorrupt_ReturnsNull()
    {
        var store = new TemplateStore(_dir);
        Directory.CreateDirectory(Path.Combine(_dir, "template"));
        File.WriteAllBytes(Path.Combine(_dir, "template", "template.coverswap"), new byte[] { 1, 2, 3 });
        Assert.Null(store.Load());
    }
}
