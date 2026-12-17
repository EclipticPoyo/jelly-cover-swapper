using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Services;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class RotateCoversTaskTests
{
    private sealed class FakeApplier : ICoverApplier
    {
        public List<(Guid Lib, string Path)> Applied { get; } = new();
        public List<Guid> Restored { get; } = new();
        public HashSet<Guid> FailApply { get; } = new();
        public HashSet<Guid> Throw { get; } = new();

        public Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct)
        {
            if (Throw.Contains(libraryId))
            {
                throw new InvalidOperationException("boom");
            }

            if (FailApply.Contains(libraryId))
            {
                return Task.FromResult(false);
            }

            Applied.Add((libraryId, imagePath));
            return Task.FromResult(true);
        }

        public Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct)
        {
            Restored.Add(library.LibraryId);
            library.BackupImagePath = null;
            return Task.FromResult(true);
        }

        public Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeSource : ICoverSource
    {
        private readonly string[] _items;

        public FakeSource(params string[] items) => _items = items;

        public IReadOnlyList<string> GetCandidates(LibrarySetting library) => _items;
    }

    private static CoverRotator Make(FakeApplier applier, params string[] items)
        => new(applier, _ => new FakeSource(items), NullLogger<CoverRotator>.Instance, new Random(1));

    private static LibrarySetting Lib(bool enabled = true) => new() { LibraryId = Guid.NewGuid(), Enabled = enabled };

    [Fact]
    public async Task EnabledLibrary_GetsNextImageApplied_AndIndexAdvances()
    {
        var a = new FakeApplier();
        var lib = Lib();
        lib.NextIndex = 1;
        var cfg = new PluginConfiguration { Libraries = { lib } };
        await Make(a, "x", "y", "z").RotateAsync(cfg, CancellationToken.None);
        Assert.Equal(("y"), a.Applied.Single().Path);
        Assert.Equal(2, lib.NextIndex);
        Assert.Equal("y", lib.LastImagePath);
    }

    [Fact]
    public async Task DisabledLibrary_IsSkipped_AndRestoredOnceIfBackupExists()
    {
        var a = new FakeApplier();
        var lib = Lib(false);
        lib.BackupImagePath = "backup.jpg";
        var cfg = new PluginConfiguration { Libraries = { lib } };
        var rot = Make(a, "x");
        await rot.RotateAsync(cfg, CancellationToken.None);
        await rot.RotateAsync(cfg, CancellationToken.None);
        Assert.Empty(a.Applied);
        Assert.Single(a.Restored);
    }

    [Fact]
    public async Task EmptyCandidates_SkipsWithoutApplying()
    {
        var a = new FakeApplier();
        var cfg = new PluginConfiguration { Libraries = { Lib() } };
        await Make(a).RotateAsync(cfg, CancellationToken.None);
        Assert.Empty(a.Applied);
    }

    [Fact]
    public async Task ApplyReturnsFalse_ContinuesToNextLibrary()
    {
        var a = new FakeApplier();
        var l1 = Lib();
        var l2 = Lib();
        a.FailApply.Add(l1.LibraryId);
        var cfg = new PluginConfiguration { Libraries = { l1, l2 } };
        await Make(a, "x").RotateAsync(cfg, CancellationToken.None);
        Assert.Equal(l2.LibraryId, a.Applied.Single().Lib);
    }

    [Fact]
    public async Task OneLibraryThrowing_DoesNotAbortOthers()
    {
        var a = new FakeApplier();
        var l1 = Lib();
        var l2 = Lib();
        a.Throw.Add(l1.LibraryId);
        var cfg = new PluginConfiguration { Libraries = { l1, l2 } };
        await Make(a, "x").RotateAsync(cfg, CancellationToken.None);
        Assert.Equal(l2.LibraryId, a.Applied.Single().Lib);
    }
}

public class ReviewFixTests
{
    private sealed class Applier : ICoverApplier
    {
        public int ApplyCount;
        public Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct) { ApplyCount++; return Task.FromResult(true); }
        public Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct) { library.BackupImagePath = null; return Task.FromResult(true); }
        public Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class Src : ICoverSource
    {
        public IReadOnlyList<string> GetCandidates(LibrarySetting library) => new[] { "only" };
    }

    private static CoverRotator Make(Applier a)
        => new(a, _ => new Src(), NullLogger<CoverRotator>.Instance, new Random(1));

    [Fact]
    public async Task SingleCandidate_IsNotReappliedEveryRun()
    {
        var a = new Applier();
        var cfg = new PluginConfiguration { Libraries = { new LibrarySetting { LibraryId = Guid.NewGuid(), Enabled = true } } };
        var rot = Make(a);
        await rot.RotateAsync(cfg, CancellationToken.None);
        await rot.RotateAsync(cfg, CancellationToken.None);
        Assert.Equal(1, a.ApplyCount);
    }

    [Fact]
    public async Task RestoreAll_RestoresBackedUpLibraries_AndDisablesThem_ReturnsCount()
    {
        var withBackup = new LibrarySetting { LibraryId = Guid.NewGuid(), Enabled = true, BackupImagePath = "b.jpg", LastImagePath = "x" };
        var without = new LibrarySetting { LibraryId = Guid.NewGuid(), Enabled = true };
        var cfg = new PluginConfiguration { Libraries = { withBackup, without } };
        var n = await Make(new Applier()).RestoreAllAsync(cfg, CancellationToken.None);
        Assert.Equal(1, n);
        Assert.False(withBackup.Enabled);
        Assert.Null(withBackup.BackupImagePath);
        Assert.Null(withBackup.LastImagePath);
        Assert.True(without.Enabled);
    }

    [Fact]
    public void Spread_CoversWholeListEvenly_WhenOverCap()
    {
        var all = Enumerable.Range(0, 1000).Select(i => i.ToString("D4")).ToList();
        var picked = ContentArtworkSource.Spread(all, 200);
        Assert.Equal(200, picked.Count);
        Assert.Equal("0000", picked[0]);
        Assert.True(string.CompareOrdinal(picked[^1], "0900") > 0);
    }

    [Fact]
    public void Spread_ReturnsAll_WhenUnderCap()
        => Assert.Equal(3, ContentArtworkSource.Spread(new[] { "a", "b", "c" }, 200).Count);
}

public class ImageTypeSelectionTests
{
    [Fact]
    public void Default_IsBackdropsOnly()
        => Assert.Equal(new[] { MediaBrowser.Model.Entities.ImageType.Backdrop }, ContentArtworkSource.TypesFor(new LibrarySetting()));

    [Fact]
    public void Flags_MapToImageTypes_InOrder()
    {
        var lib = new LibrarySetting { UseBackdrops = false, UsePosters = true, UseThumbs = true, UseBanners = true };
        Assert.Equal(
            new[]
            {
                MediaBrowser.Model.Entities.ImageType.Primary,
                MediaBrowser.Model.Entities.ImageType.Thumb,
                MediaBrowser.Model.Entities.ImageType.Banner,
            },
            ContentArtworkSource.TypesFor(lib));
    }

    [Fact]
    public void NothingSelected_ReturnsEmpty()
        => Assert.Empty(ContentArtworkSource.TypesFor(new LibrarySetting { UseBackdrops = false }));
}
