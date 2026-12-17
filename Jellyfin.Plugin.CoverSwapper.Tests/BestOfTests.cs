using Jellyfin.Plugin.CoverSwapper.Scoring;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class BestOfTests
{
    private sealed record Item(Guid Id, double? Score);

    private static List<Item> Make(params double?[] scores) => scores.Select(s => new Item(Guid.NewGuid(), s)).ToList();

    private static IReadOnlyList<Item> Run(List<Item> items, int percent, params Item[] excluded)
        => BestOf.Select(items, percent, i => i.Id, i => i.Score, excluded.Select(e => e.Id).ToHashSet());

    [Fact]
    public void Percent25Of8_Keeps2()
    {
        var items = Make(1, 8, 3, 9, 2, 7, 4, 5);
        Assert.Equal(new double?[] { 9, 8 }, Run(items, 25).Select(i => i.Score));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(1)]
    public void FewTitles_StillKeepsOne(int count)
        => Assert.Single(Run(Make(Enumerable.Range(1, count).Select(i => (double?)i).ToArray()), 25));

    [Fact]
    public void Blacklisted_AreRemovedBeforeRanking()
    {
        var items = Make(9, 8, 7, 6, 5);
        var kept = Run(items, 25, items[0]);
        Assert.Equal(8, Assert.Single(kept).Score);
    }

    [Fact]
    public void Unscored_DroppedWhenOn_KeptWhenOff()
    {
        var items = Make(9, null, 7);
        Assert.DoesNotContain(Run(items, 100), i => i.Score is null);
        Assert.Equal(3, Run(items, 0).Count);
    }

    [Fact]
    public void Percent100_KeepsAllScored()
        => Assert.Equal(3, Run(Make(1, 2, 3), 100).Count);

    [Fact]
    public void Empty_ReturnsEmpty()
        => Assert.Empty(Run(new List<Item>(), 25));

    [Fact]
    public void EqualScores_BreakTiesByIdSoResultIsStable()
    {
        var items = Make(5, 5, 5, 5);
        var first = Run(items, 50).Select(i => i.Id).ToList();
        var second = Run(Enumerable.Reverse(items).ToList(), 50).Select(i => i.Id).ToList();
        Assert.Equal(first, second);
    }
}
