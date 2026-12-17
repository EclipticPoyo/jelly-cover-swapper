using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Services;
using Jellyfin.Plugin.CoverSwapper.Sources;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Tasks;

public class RotateCoversTask : IScheduledTask
{
    private readonly CoverRotator _rotator;
    private readonly Images.ImageStore _images;
    private readonly RatingsRefresher _ratings;
    private readonly ContentArtworkSource _source;
    private readonly ILogger<RotateCoversTask> _logger;

    public RotateCoversTask(CoverRotator rotator, Images.ImageStore images, RatingsRefresher ratings, ContentArtworkSource source, ILogger<RotateCoversTask> logger)
    {
        _rotator = rotator;
        _images = images;
        _ratings = ratings;
        _source = source;
        _logger = logger;
    }

    public string Name => "Rotate library covers";

    public string Key => "CoverSwapperRotate";

    public string Description => "Replaces each enabled library's cover image with the next one from its source.";

    public string Category => "Cover Swapper";

    /// <summary>Libraries whose covers are ranked by score, so their titles' scores need refreshing before rotating.</summary>
    public static IReadOnlyList<LibrarySetting> LibrariesNeedingScores(PluginConfiguration cfg)
        => cfg.Libraries.Where(l => l.Enabled && l.Source == SourceKind.ContentArtwork && l.BestPercent > 0).ToList();

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
        _images.MigrateLegacyFolders(plugin.Configuration);
        try
        {
            var titles = LibrariesNeedingScores(plugin.Configuration).SelectMany(l => _source.LibraryTitles(l.LibraryId)).ToList();
            await _ratings.RefreshAsync(titles, plugin.Configuration.TmdbApiKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Refreshing title scores failed; using what is cached");
        }

        await _rotator.RotateAsync(plugin.Configuration, cancellationToken).ConfigureAwait(false);
        plugin.SaveConfiguration();
        progress.Report(100);
    }

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        var minutes = Math.Max(1, Plugin.Instance?.Configuration.IntervalMinutes ?? 30);
        yield return new TaskTriggerInfo
        {
            Type = TaskTriggerInfoType.IntervalTrigger,
            IntervalTicks = TimeSpan.FromMinutes(minutes).Ticks,
        };
    }
}
