using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Tasks;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class RefreshSelectionTests
{
    [Fact]
    public void OnlyEnabledArtworkLibraries_WithBestPercentOn_NeedScores()
    {
        var want = new LibrarySetting { Enabled = true, BestPercent = 25 };
        var cfg = new PluginConfiguration
        {
            Libraries =
            {
                want,
                new LibrarySetting { Enabled = false, BestPercent = 25 },
                new LibrarySetting { Enabled = true, BestPercent = 0 },
                new LibrarySetting { Enabled = true, BestPercent = 25, Source = SourceKind.Folder },
            },
        };
        Assert.Equal(new[] { want }, RotateCoversTask.LibrariesNeedingScores(cfg));
    }
}
