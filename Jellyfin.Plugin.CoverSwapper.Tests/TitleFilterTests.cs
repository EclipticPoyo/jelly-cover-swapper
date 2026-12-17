using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TitleFilterTests
{
    private static readonly Guid Id = Guid.NewGuid();

    [Fact]
    public void NormalTitle_IsAllowed()
        => Assert.True(ContentArtworkSource.IsAllowed(new LibrarySetting(), Id));

    [Fact]
    public void ExcludedTitle_IsNotAllowed()
        => Assert.False(ContentArtworkSource.IsAllowed(new LibrarySetting { ExcludedItemIds = { Id } }, Id));
}
