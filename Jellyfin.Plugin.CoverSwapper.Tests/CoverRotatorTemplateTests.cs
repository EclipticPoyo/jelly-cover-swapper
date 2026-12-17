using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Services;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Jellyfin.Plugin.CoverSwapper.Templates;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class CoverRotatorTemplateTests
{
    private sealed class Applier : ICoverApplier
    {
        public List<string> Applied { get; } = new();

        public Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct) { Applied.Add(imagePath); return Task.FromResult(true); }

        public Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct) => Task.FromResult(true);

        public Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class Source : ICoverSource
    {
        private readonly string[] _items;

        public Source(params string[] items) => _items = items;

        public IReadOnlyList<string> GetCandidates(LibrarySetting library) => _items;
    }

    private sealed class Compositor : ICoverCompositor
    {
        public List<(string Backdrop, string Name, string Out)> Calls { get; } = new();

        public bool Throw { get; set; }

        public void Compose(string backdropPath, TemplateFile template, string libraryName, string outPath)
        {
            if (Throw) throw new InvalidOperationException("boom");
            Calls.Add((backdropPath, libraryName, outPath));
        }
    }

    private static readonly TemplateFile Tpl = new(new TemplateSpec(), Array.Empty<byte>(), Array.Empty<byte>());

    private static CoverRotator Make(Applier a, Compositor c, Func<TemplateFile?> tpl, Func<Guid, string?> name, params string[] items)
        => new(a, _ => new Source(items), NullLogger<CoverRotator>.Instance, new Random(1), c, tpl, name, "comp");

    private static LibrarySetting Lib(bool useTemplate = true, SourceKind source = SourceKind.ContentArtwork)
        => new() { LibraryId = Guid.NewGuid(), Enabled = true, UseTemplate = useTemplate, Source = source };

    [Fact]
    public async Task UseTemplate_AppliesComposite_AndRecordsSourceAsLast()
    {
        var a = new Applier(); var c = new Compositor(); var lib = Lib();
        await Make(a, c, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { lib } }, CancellationToken.None);
        Assert.Equal("x.jpg", c.Calls.Single().Backdrop);
        Assert.Equal("Anime", c.Calls.Single().Name);
        Assert.Equal(c.Calls.Single().Out, a.Applied.Single());
        Assert.EndsWith(lib.LibraryId + ".png", a.Applied.Single());
        Assert.Equal("x.jpg", lib.LastImagePath);
    }

    [Fact]
    public async Task UseTemplateButNoTemplate_AppliesPlainArtwork()
    {
        var a = new Applier(); var c = new Compositor();
        await Make(a, c, () => null, _ => "Anime", "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { Lib() } }, CancellationToken.None);
        Assert.Empty(c.Calls);
        Assert.Equal("x.jpg", a.Applied.Single());
    }

    [Fact]
    public async Task ApplyTemplateToAll_ComposesEvenWhenLibraryFlagIsOff_ButNotForUploadedImages()
    {
        var a = new Applier(); var c = new Compositor();
        var cfg = new PluginConfiguration { ApplyTemplateToAll = true, Libraries = { Lib(useTemplate: false) } };
        await Make(a, c, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(cfg, CancellationToken.None);
        Assert.Single(c.Calls);

        var a2 = new Applier(); var c2 = new Compositor();
        var cfg2 = new PluginConfiguration { ApplyTemplateToAll = true, Libraries = { Lib(useTemplate: false, source: SourceKind.Folder) } };
        await Make(a2, c2, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(cfg2, CancellationToken.None);
        Assert.Empty(c2.Calls);
    }

    [Fact]
    public async Task TemplateNotRequested_AppliesPlainArtwork()
    {
        var a = new Applier(); var c = new Compositor();
        await Make(a, c, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { Lib(useTemplate: false) } }, CancellationToken.None);
        Assert.Empty(c.Calls);
        Assert.Equal("x.jpg", a.Applied.Single());
    }

    [Fact]
    public async Task FolderSource_IgnoresTemplate()
    {
        var a = new Applier(); var c = new Compositor();
        await Make(a, c, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { Lib(source: SourceKind.Folder) } }, CancellationToken.None);
        Assert.Empty(c.Calls);
        Assert.Equal("x.jpg", a.Applied.Single());
    }

    [Fact]
    public async Task RenamedLibrary_UsesNewNameNextRun()
    {
        var a = new Applier(); var c = new Compositor(); var name = "Anime";
        var rot = Make(a, c, () => Tpl, _ => name, "x.jpg", "y.jpg");
        var cfg = new PluginConfiguration { Libraries = { Lib() } };
        await rot.RotateAsync(cfg, CancellationToken.None);
        name = "Cartoons";
        await rot.RotateAsync(cfg, CancellationToken.None);
        Assert.Equal(new[] { "Anime", "Cartoons" }, c.Calls.Select(x => x.Name));
    }

    [Fact]
    public async Task MissingLibraryName_AppliesPlainArtwork()
    {
        var a = new Applier(); var c = new Compositor();
        await Make(a, c, () => Tpl, _ => null, "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { Lib() } }, CancellationToken.None);
        Assert.Equal("x.jpg", a.Applied.Single());
    }

    [Fact]
    public async Task ComposeThrows_FallsBackToPlain_AndContinues()
    {
        var a = new Applier(); var c = new Compositor { Throw = true }; var l1 = Lib(); var l2 = Lib(useTemplate: false);
        await Make(a, c, () => Tpl, _ => "Anime", "x.jpg").RotateAsync(new PluginConfiguration { Libraries = { l1, l2 } }, CancellationToken.None);
        Assert.Equal(new[] { "x.jpg", "x.jpg" }, a.Applied);
    }
}
