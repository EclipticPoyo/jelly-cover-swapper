using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TitleFilterTests
{
    private static readonly Guid Id = Guid.NewGuid();

    [Fact]
    public void NoFilters_AllowsEverything()
        => Assert.True(ContentArtworkSource.IsAllowed(new PluginConfiguration(), new LibrarySetting(), Id, null));

    [Theory]
    [InlineData(6.4f, false)]
    [InlineData(6.5f, true)]
    [InlineData(9f, true)]
    public void MinRating_SkipsLowerRated(float rating, bool allowed)
        => Assert.Equal(allowed, ContentArtworkSource.IsAllowed(new PluginConfiguration { MinRating = 6.5 }, new LibrarySetting(), Id, rating));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Unrated_FollowsSkipUnrated_OnlyWhenMinimumIsSet(bool skipUnrated, bool allowed)
        => Assert.Equal(allowed, ContentArtworkSource.IsAllowed(new PluginConfiguration { MinRating = 6, SkipUnrated = skipUnrated }, new LibrarySetting(), Id, null));

    [Fact]
    public void SkipUnrated_WithoutMinimum_IsIgnored()
        => Assert.True(ContentArtworkSource.IsAllowed(new PluginConfiguration { SkipUnrated = true }, new LibrarySetting(), Id, null));

    [Fact]
    public void ExcludedTitle_IsSkipped_EvenWhenWellRated()
        => Assert.False(ContentArtworkSource.IsAllowed(new PluginConfiguration(), new LibrarySetting { ExcludedItemIds = { Id } }, Id, 9.5f));

    [Theory]
    [InlineData(59f, false)]
    [InlineData(60f, true)]
    public void MinCriticRating_SkipsLowerRated(float critic, bool allowed)
        => Assert.Equal(allowed, ContentArtworkSource.IsAllowed(new PluginConfiguration { MinCriticRating = 60 }, new LibrarySetting(), Id, 8f, critic));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void NoCriticRating_FollowsSkipUnrated(bool skipUnrated, bool allowed)
        => Assert.Equal(allowed, ContentArtworkSource.IsAllowed(new PluginConfiguration { MinCriticRating = 60, SkipUnrated = skipUnrated }, new LibrarySetting(), Id, 8f, null));

    [Fact]
    public void TopRated_KeepsHighestN_UnratedLast()
    {
        var items = new float?[] { 5f, null, 9f, 7f, 8f };
        Assert.Equal(new float?[] { 9f, 8f }, ContentArtworkSource.TopRated(items, r => r, 2));
        Assert.Equal(5, ContentArtworkSource.TopRated(items, r => r, null).Count);
        Assert.Equal(5, ContentArtworkSource.TopRated(items, r => r, 0).Count);
        Assert.Null(ContentArtworkSource.TopRated(items, r => r, 5).Last());
    }

    private sealed record T(Guid Id, float? R, float? C);

    private static IReadOnlyList<T> Run(PluginConfiguration cfg, LibrarySetting lib, IEnumerable<T> items, bool view)
        => view
            ? ContentArtworkSource.SkipListView(items, cfg, lib, t => t.Id, t => t.R, t => t.C)
            : ContentArtworkSource.SelectPool(items, cfg, lib, t => t.Id, t => t.R, t => t.C);

    [Fact]
    public void SkipList_ShowsOnlyThePool_PlusUnskippableExcluded()
    {
        var good = new T(Guid.NewGuid(), 9f, null);
        var low = new T(Guid.NewGuid(), 4f, null);
        var skippedGood = new T(Guid.NewGuid(), 8f, null);
        var skippedLow = new T(Guid.NewGuid(), 3f, null);
        var cfg = new PluginConfiguration { MinRating = 6 };
        var lib = new LibrarySetting { ExcludedItemIds = { skippedGood.Id, skippedLow.Id } };
        var all = new[] { good, low, skippedGood, skippedLow };

        Assert.Equal(new[] { good }, Run(cfg, lib, all, false));
        Assert.Equal(new[] { good, skippedGood }, Run(cfg, lib, all, true));
    }

    [Fact]
    public void SkipList_TopN_ExcludedTitlesDoNotTakeSlots()
    {
        var a = new T(Guid.NewGuid(), 9f, null);
        var b = new T(Guid.NewGuid(), 8f, null);
        var c = new T(Guid.NewGuid(), 7f, null);
        var cfg = new PluginConfiguration { TopRatedCount = 1 };
        var lib = new LibrarySetting { ExcludedItemIds = { a.Id } };
        Assert.Equal(new[] { b }, Run(cfg, lib, new[] { a, b, c }, false));
        Assert.Equal(new[] { a, b }, Run(cfg, lib, new[] { a, b, c }, true));
    }
}
