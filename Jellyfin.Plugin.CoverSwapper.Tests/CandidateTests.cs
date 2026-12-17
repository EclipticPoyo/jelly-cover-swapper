using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Sources;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class CandidateTests
{
    private static Guid Id(int n) => new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static TitleInfo Title(int n, int backdrops = 1)
        => new(Id(n), "t" + n, TitleKind.Movie, null, null, null, null, null, false,
            new Dictionary<ImageType, IReadOnlyList<string>> { [ImageType.Backdrop] = Enumerable.Range(0, backdrops).Select(i => $"t{n}-{i}.jpg").ToList() });

    private static Func<TitleInfo, double?> Scores(params (int N, double? S)[] s)
        => t => s.FirstOrDefault(x => Id(x.N) == t.Id).S;

    private static bool Usable(string p, ImageType _) => !p.Contains("small", StringComparison.Ordinal);

    private static IReadOnlyList<string> Build(IReadOnlyList<TitleInfo> titles, LibrarySetting lib, Func<TitleInfo, double?> score, int seed = 1)
        => CandidateBuilder.Build(titles, lib, score, Usable, new Random(seed));

    [Fact]
    public void OneCandidatePerTitle_InTitleIdOrder_WhateverTheImageCount()
    {
        var titles = new[] { Title(2, backdrops: 1), Title(1, backdrops: 10) };
        var lib = new LibrarySetting { BestPercent = 0 };
        for (var seed = 0; seed < 50; seed++)
        {
            var c = Build(titles, lib, _ => null, seed);
            Assert.Equal(2, c.Count);
            Assert.StartsWith("t1-", c[0]);
            Assert.Equal("t2-0.jpg", c[1]);
        }
    }

    [Fact]
    public void Percent25Of8_KeepsTheTwoBest()
    {
        var titles = Enumerable.Range(1, 8).Select(n => Title(n)).ToList();
        var c = Build(titles, new LibrarySetting { BestPercent = 25 }, Scores(Enumerable.Range(1, 8).Select(n => (n, (double?)n)).ToArray()));
        Assert.Equal(new[] { "t7-0.jpg", "t8-0.jpg" }, c);
    }

    [Fact]
    public void PercentOff_ReturnsEveryNonSkippedTitle_UnscoredIncluded()
    {
        var titles = new[] { Title(1), Title(2), Title(3) };
        var lib = new LibrarySetting { BestPercent = 0, ExcludedItemIds = { Id(2) } };
        Assert.Equal(new[] { "t1-0.jpg", "t3-0.jpg" }, Build(titles, lib, _ => null));
    }

    [Fact]
    public void SkippedTopTitle_TakesNoSlot()
    {
        var titles = Enumerable.Range(1, 5).Select(n => Title(n)).ToList();
        var lib = new LibrarySetting { BestPercent = 25, ExcludedItemIds = { Id(5) } };
        Assert.Equal(new[] { "t4-0.jpg" }, Build(titles, lib, Scores((1, 1), (2, 2), (3, 3), (4, 4), (5, 5))));
    }

    [Fact]
    public void TitleWithOnlyUnusableImages_IsNotRanked_AndDoesNotDisplaceOthers()
    {
        var bad = Title(9) with { Images = new Dictionary<ImageType, IReadOnlyList<string>> { [ImageType.Backdrop] = new[] { "small.jpg" } } };
        var titles = new[] { Title(1), Title(2), Title(3), Title(4), bad };
        var c = Build(titles, new LibrarySetting { BestPercent = 25 }, Scores((1, 1), (2, 2), (3, 3), (4, 4), (9, 10)));
        Assert.Equal(new[] { "t4-0.jpg" }, c);
    }

    [Fact]
    public void AllUnscored_WhilePercentIsOn_ReturnsNothing()
        => Assert.Empty(Build(new[] { Title(1), Title(2) }, new LibrarySetting { BestPercent = 25 }, _ => null));

    [Fact]
    public void NoImageTypesChosen_ReturnsNothing()
        => Assert.Empty(Build(new[] { Title(1) }, new LibrarySetting { UseBackdrops = false, BestPercent = 0 }, _ => null));

    [Fact]
    public void TitleOwningTheLastImage_IsRepresentedByExactlyThatPath()
    {
        var titles = new[] { Title(1, backdrops: 5), Title(2) };
        var lib = new LibrarySetting { BestPercent = 0, LastImagePath = "t1-3.jpg" };
        for (var seed = 0; seed < 30; seed++)
        {
            Assert.Equal("t1-3.jpg", Build(titles, lib, _ => null, seed)[0]);
        }

    }

    [Fact]
    public void SingleKeptTitle_StillRotatesAmongItsOwnImages()
    {
        var lib = new LibrarySetting { BestPercent = 0, LastImagePath = "t1-3.jpg" };
        for (var seed = 0; seed < 30; seed++)
        {
            var c = Assert.Single(Build(new[] { Title(1, backdrops: 5) }, lib, _ => null, seed));
            Assert.StartsWith("t1-", c);
            Assert.NotEqual("t1-3.jpg", c);
        }
    }

    [Fact]
    public void Overview_MarksOnlyTheKeptTitlesAsBest()
    {
        var titles = Enumerable.Range(1, 8).Select(n => Title(n)).ToList();
        var lib = new LibrarySetting { BestPercent = 25, ExcludedItemIds = { Id(8) } };
        var rows = CandidateBuilder.Overview(titles, lib, Scores(Enumerable.Range(1, 8).Select(n => (n, (double?)n)).ToArray()), Usable);
        Assert.Equal(8, rows.Count);
        Assert.Equal(new[] { 6, 7 }.Select(Id).ToHashSet(), rows.Where(r => r.InBest).Select(r => r.Title.Id).ToHashSet());
        Assert.Equal(3, rows.First(r => r.Title.Id == Id(3)).Score);
    }
}
