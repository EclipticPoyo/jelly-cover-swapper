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
}
