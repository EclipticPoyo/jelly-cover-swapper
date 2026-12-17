using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Sources;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class WhitelistTests
{
    private static Guid Id(int n) => new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static TitleInfo Title(int n, bool art = true)
        => new(Id(n), "t" + n, TitleKind.Movie, null, null, null, null, null, false,
            new Dictionary<ImageType, IReadOnlyList<string>> { [ImageType.Backdrop] = art ? new[] { $"t{n}.jpg" } : Array.Empty<string>() });

    private static Func<TitleInfo, double?> Scores(params (int N, double? S)[] s) => t => s.FirstOrDefault(x => Id(x.N) == t.Id).S;

    private static IReadOnlyList<string> Build(IReadOnlyList<TitleInfo> titles, LibrarySetting lib, Func<TitleInfo, double?> score)
        => CandidateBuilder.Build(titles, lib, score, (_, _) => true, new Random(1));

    private static readonly (int, double?)[] EightScores = Enumerable.Range(1, 8).Select(n => (n, (double?)n)).ToArray();

    [Fact]
    public void Whitelist_BypassesTheTopPercentAndTheMinimum_AndTakesNoSlot()
    {
        var titles = Enumerable.Range(1, 8).Select(n => Title(n)).ToList();
        var lib = new LibrarySetting { BestPercent = 25, WhitelistedItemIds = { Id(1) } };
        Assert.Equal(new[] { "t1.jpg", "t7.jpg", "t8.jpg" }, Build(titles, lib, Scores(EightScores)));
        lib = new LibrarySetting { BestPercent = 100, MinScore = 7, WhitelistedItemIds = { Id(1) } };
        Assert.Equal(new[] { "t1.jpg", "t7.jpg", "t8.jpg" }, Build(titles, lib, Scores(EightScores)));
    }

    [Fact]
    public void Whitelist_WorksForAnUnscoredTitle()
    {
        var titles = new[] { Title(1), Title(2) };
        var lib = new LibrarySetting { BestPercent = 50, WhitelistedItemIds = { Id(2) } };
        Assert.Equal(new[] { "t1.jpg", "t2.jpg" }, Build(titles, lib, Scores((1, 9))));
    }

    [Fact]
    public void Blacklist_WinsOverWhitelist()
    {
        var titles = new[] { Title(1), Title(2) };
        var lib = new LibrarySetting { BestPercent = 0, WhitelistedItemIds = { Id(1) }, BlacklistedItemIds = { Id(1) } };
        Assert.Equal(new[] { "t2.jpg" }, Build(titles, lib, _ => null));
    }

    [Fact]
    public void Whitelist_NeedsUsableArt()
    {
        var titles = new[] { Title(1, art: false), Title(2) };
        var lib = new LibrarySetting { BestPercent = 100, WhitelistedItemIds = { Id(1) } };
        Assert.Equal(new[] { "t2.jpg" }, Build(titles, lib, Scores((2, 5))));
        var o = CandidateBuilder.Overview(titles, lib, Scores((2, 5)), (_, _) => true);
        Assert.Equal(TitleStatus.NoArt, o.Single(x => x.Title.Id == Id(1)).Status);
    }

    [Fact]
    public void Overview_MarksWhitelistedTitles()
    {
        var titles = Enumerable.Range(1, 8).Select(n => Title(n)).ToList();
        var lib = new LibrarySetting { BestPercent = 25, WhitelistedItemIds = { Id(1) } };
        var o = CandidateBuilder.Overview(titles, lib, Scores(EightScores), (_, _) => true);
        Assert.Equal(TitleStatus.Whitelisted, o.Single(x => x.Title.Id == Id(1)).Status);
        Assert.Equal(TitleStatus.Used, o.Single(x => x.Title.Id == Id(8)).Status);
        Assert.Equal(TitleStatus.OutsideTop, o.Single(x => x.Title.Id == Id(2)).Status);
    }

    [Fact]
    public void Overview_AutoUsed_IgnoresTheListsSoARowKnowsWhatUntickingMeans()
    {
        var titles = Enumerable.Range(1, 8).Select(n => Title(n)).ToList();
        // 8 is top and would be used automatically, but is blacklisted; 1 would not be used, but is whitelisted.
        var lib = new LibrarySetting { BestPercent = 25, BlacklistedItemIds = { Id(8) }, WhitelistedItemIds = { Id(1) } };
        var o = CandidateBuilder.Overview(titles, lib, Scores(EightScores), (_, _) => true);
        Assert.True(o.Single(x => x.Title.Id == Id(8)).AutoUsed);
        Assert.Equal(TitleStatus.Blacklisted, o.Single(x => x.Title.Id == Id(8)).Status);
        Assert.False(o.Single(x => x.Title.Id == Id(1)).AutoUsed);
        Assert.Equal(TitleStatus.Whitelisted, o.Single(x => x.Title.Id == Id(1)).Status);
        Assert.True(o.Single(x => x.Title.Id == Id(7)).AutoUsed);
        Assert.False(o.Single(x => x.Title.Id == Id(3)).AutoUsed);
    }

    [Fact]
    public void Overview_AutoUsed_IsFalseWithoutUsableArt()
    {
        var o = CandidateBuilder.Overview(new[] { Title(1, art: false) }, new LibrarySetting { BestPercent = 0 }, _ => null, (_, _) => true);
        Assert.False(o[0].AutoUsed);
    }

    [Fact]
    public void WithPreview_CopiesTheWhitelist()
    {
        var lib = new LibrarySetting { WhitelistedItemIds = { Id(1) } };
        var copy = lib.WithPreview(10, null);
        copy.WhitelistedItemIds.Add(Id(2));
        Assert.Single(lib.WhitelistedItemIds);
        Assert.Equal(2, copy.WhitelistedItemIds.Count);
    }

    [Fact]
    public void RefreshTask_RanksALibraryWithOnlyAnWhitelist_AsStill()
    {
        // Whitelisted titles do not by themselves make a library need scores.
        var cfg = new PluginConfiguration { Libraries = { new LibrarySetting { Enabled = true, BestPercent = 0, WhitelistedItemIds = { Id(1) } } } };
        Assert.Empty(Jellyfin.Plugin.CoverSwapper.Tasks.RefreshScoresTask.LibrariesNeedingScores(cfg));
    }
}
