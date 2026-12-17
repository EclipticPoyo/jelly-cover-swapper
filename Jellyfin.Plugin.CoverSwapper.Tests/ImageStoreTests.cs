using System.IO.Compression;
using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Images;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Jellyfin.Plugin.CoverSwapper.Tests.Fixtures;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ImageStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cs-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _lib = Guid.NewGuid();
    private readonly ImageStore _store;

    public ImageStoreTests()
    {
        Directory.CreateDirectory(_dir);
        _store = new ImageStore(_dir);
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private static MemoryStream Ms(byte[] b) => new(b);

    private static MemoryStream ZipOf(params (string Name, byte[] Data)[] entries)
    {
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (n, d) in entries)
            {
                using var s = z.CreateEntry(n).Open();
                s.Write(d);
            }
        }

        ms.Position = 0;
        return ms;
    }

    [Fact]
    public void SingleImage_IsStoredWithGeneratedName()
    {
        var (added, err) = _store.Add(_lib, Ms(TemplateFixtures.Png(10, 10)));
        Assert.Null(err);
        Assert.Equal(1, added);
        var file = Assert.Single(_store.List(_lib));
        Assert.EndsWith(".png", file);
        Assert.Matches(@"^\d{19}-[0-9a-f]{8}\.png$", Path.GetFileName(file));
    }

    [Fact]
    public void NonImageNonZip_IsRejected()
    {
        var (added, err) = _store.Add(_lib, Ms("hello"u8.ToArray()));
        Assert.Equal(0, added);
        Assert.NotNull(err);
        Assert.Empty(_store.List(_lib));
    }

    [Fact]
    public void CorruptImage_IsRejected()
    {
        var png = TemplateFixtures.Png(10, 10);
        var (added, err) = _store.Add(_lib, Ms(png[..20]));
        Assert.Equal(0, added);
        Assert.NotNull(err);
    }

    [Fact]
    public void Zip_KeepsOnlyImages_IncludingNested_AndNeverUsesEntryPaths()
    {
        var png = TemplateFixtures.Png(8, 8);
        var zip = ZipOf(("a.png", png), ("sub/b.png", png), ("../evil.png", png), ("notes.txt", "x"u8.ToArray()), ("bad.png", new byte[] { 1, 2, 3 }));
        var (added, err) = _store.Add(_lib, zip);
        Assert.Null(err);
        Assert.Equal(3, added);
        Assert.Equal(3, _store.List(_lib).Count);
        Assert.False(File.Exists(Path.Combine(_dir, "evil.png")));
        Assert.False(File.Exists(Path.Combine(_dir, "covers", "evil.png")));
        Assert.All(Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories), f => Assert.Matches(@"\d{19}-[0-9a-f]{8}\.png$", f));
    }

    [Fact]
    public void ZipWithNoImages_IsRejected()
    {
        var (added, err) = _store.Add(_lib, ZipOf(("notes.txt", "x"u8.ToArray())));
        Assert.Equal(0, added);
        Assert.NotNull(err);
    }

    [Fact]
    public void ZipOverEntryLimit_IsRejected()
    {
        var png = TemplateFixtures.Png(2, 2);
        var entries = Enumerable.Range(0, ImageStore.MaxZipEntries + 1).Select(i => ($"{i}.png", png)).ToArray();
        var (added, err) = _store.Add(_lib, ZipOf(entries));
        Assert.Equal(0, added);
        Assert.NotNull(err);
    }

    [Fact]
    public void Resolve_OnlyAcceptsListedNames()
    {
        _store.Add(_lib, Ms(TemplateFixtures.Png(4, 4)));
        var name = Path.GetFileName(_store.List(_lib).Single());
        Assert.NotNull(_store.Resolve(_lib, name));
        Assert.Null(_store.Resolve(_lib, "../" + name));
        Assert.Null(_store.Resolve(_lib, "missing.png"));
        Assert.False(_store.Delete(_lib, "sub/x.png"));
    }

    [Fact]
    public void Delete_RemovesImage_AndThumbIsJpeg()
    {
        _store.Add(_lib, Ms(TemplateFixtures.Png(600, 400)));
        var name = Path.GetFileName(_store.List(_lib).Single());
        var thumb = _store.Thumb(_lib, name);
        Assert.NotNull(thumb);
        Assert.Equal(0xFF, thumb![0]);
        Assert.True(_store.Delete(_lib, name));
        Assert.Empty(_store.List(_lib));
    }

    [Fact]
    public void UploadedSource_ListsLibraryImages()
    {
        _store.Add(_lib, Ms(TemplateFixtures.Png(4, 4)));
        _store.Add(_lib, Ms(TemplateFixtures.Png(5, 5)));
        var src = new UploadedSource(_store);
        Assert.Equal(2, src.GetCandidates(new LibrarySetting { LibraryId = _lib, Source = SourceKind.Folder }).Count);
        Assert.Empty(src.GetCandidates(new LibrarySetting { LibraryId = Guid.NewGuid() }));
    }

    [Fact]
    public void Migration_CopiesGoodFolder_KeepsSource_ClearsPath_AndLeavesMissingFolderAlone()
    {
        var src = Path.Combine(_dir, "old");
        Directory.CreateDirectory(src);
        File.WriteAllBytes(Path.Combine(src, "a.png"), TemplateFixtures.Png(4, 4));
        File.WriteAllText(Path.Combine(src, "n.txt"), "x");
        var good = new LibrarySetting { LibraryId = _lib, Source = SourceKind.Folder, FolderPath = src };
        var bad = new LibrarySetting { LibraryId = Guid.NewGuid(), Source = SourceKind.Folder, FolderPath = Path.Combine(_dir, "gone") };
        var cfg = new PluginConfiguration { Libraries = { good, bad } };

        Assert.True(_store.MigrateLegacyFolders(cfg));
        Assert.Null(good.FolderPath);
        Assert.Single(_store.List(_lib));
        Assert.True(File.Exists(Path.Combine(src, "a.png")));
        Assert.NotNull(bad.FolderPath);
        Assert.False(_store.MigrateLegacyFolders(new PluginConfiguration { Libraries = { good } }));
    }
}
