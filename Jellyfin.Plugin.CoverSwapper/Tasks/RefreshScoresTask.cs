using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Sources;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Tasks;

/// <summary>Fetches AniList and TMDB scores into the on-disk caches. Runs weekly and at server start, never during rotation, so the APIs are asked rarely.</summary>
public class RefreshScoresTask : IScheduledTask
{
    private readonly RatingsRefresher _ratings;
    private readonly ContentArtworkSource _source;
    private readonly ILogger<RefreshScoresTask> _logger;

    public RefreshScoresTask(RatingsRefresher ratings, ContentArtworkSource source, ILogger<RefreshScoresTask> logger)
    {
        _ratings = ratings;
        _source = source;
        _logger = logger;
    }

    public string Name => "Refresh title scores";

    public string Key => "CoverSwapperRefreshScores";

    public string Description => "Fetches AniList, IMDb (via OMDb) and TMDB scores for libraries that filter titles by score, and keeps them for 30 days. Changing covers only reads these saved scores.";

    public string Category => "Cover Swapper";

    /// <summary>Libraries whose covers are ranked by score, so their titles' scores need fetching.</summary>
    public static IReadOnlyList<LibrarySetting> LibrariesNeedingScores(PluginConfiguration cfg)
        => cfg.Libraries.Where(l => l.Enabled && l.Source == SourceKind.ContentArtwork && (l.BestPercent > 0 || l.MinScore is not null)).ToList();

    public static IEnumerable<TaskTriggerInfo> DefaultTriggers()
    {
        yield return new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger };
        yield return new TaskTriggerInfo
        {
            Type = TaskTriggerInfoType.WeeklyTrigger,
            DayOfWeek = DayOfWeek.Sunday,
            TimeOfDayTicks = TimeSpan.FromHours(3).Ticks,
        };
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => DefaultTriggers();

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
        try
        {
            var titles = LibrariesNeedingScores(plugin.Configuration).SelectMany(l => _source.LibraryTitles(l.LibraryId)).ToList();
            await _ratings.RefreshAsync(titles, plugin.Configuration.TmdbApiKey, cancellationToken, plugin.Configuration.OmdbApiKey).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Refreshing title scores failed; using what is cached");
        }

        progress.Report(100);
    }
}
