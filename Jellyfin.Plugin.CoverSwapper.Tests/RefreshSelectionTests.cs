using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Tasks;
using MediaBrowser.Model.Tasks;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class RefreshSelectionTests
{
    [Fact]
    public void OnlyEnabledArtworkLibraries_RankingByScore_NeedScores()
    {
        var want = new LibrarySetting { Enabled = true, BestPercent = 25 };
        var minOnly = new LibrarySetting { Enabled = true, BestPercent = 0, MinScore = 7 };
        var cfg = new PluginConfiguration
        {
            Libraries =
            {
                want,
                new LibrarySetting { Enabled = false, BestPercent = 25 },
                new LibrarySetting { Enabled = true, BestPercent = 0 },
                new LibrarySetting { Enabled = true, BestPercent = 25, Source = SourceKind.Folder },
                minOnly,
            },
        };
        Assert.Equal(new[] { want, minOnly }, RefreshScoresTask.LibrariesNeedingScores(cfg));
    }

    [Fact]
    public void ScoreRefresh_RunsAtStartupAndWeekly_NotOnAnInterval()
    {
        var triggers = RefreshScoresTask.DefaultTriggers().ToList();
        Assert.Contains(triggers, t => t.Type == TaskTriggerInfoType.StartupTrigger);
        var weekly = Assert.Single(triggers, t => t.Type == TaskTriggerInfoType.WeeklyTrigger);
        Assert.Equal(DayOfWeek.Sunday, weekly.DayOfWeek);
        Assert.Equal(TimeSpan.FromHours(3).Ticks, weekly.TimeOfDayTicks);
        Assert.DoesNotContain(triggers, t => t.Type == TaskTriggerInfoType.IntervalTrigger);
    }

    [Fact]
    public void PerRunLookupCap_CoversALargeLibraryInOneWeeklyRun()
        => Assert.Equal(2000, Jellyfin.Plugin.CoverSwapper.Scoring.RatingsRefresher.MaxLookupsPerRun);
}
