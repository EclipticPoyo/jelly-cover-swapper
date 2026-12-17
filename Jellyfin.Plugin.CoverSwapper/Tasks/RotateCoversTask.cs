using Jellyfin.Plugin.CoverSwapper.Services;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.CoverSwapper.Tasks;

public class RotateCoversTask : IScheduledTask
{
    private readonly CoverRotator _rotator;
    private readonly Images.ImageStore _images;

    public RotateCoversTask(CoverRotator rotator, Images.ImageStore images)
    {
        _rotator = rotator;
        _images = images;
    }

    public string Name => "Rotate library covers";

    public string Key => "CoverSwapperRotate";

    public string Description => "Replaces each enabled library's cover image with the next one from its source. Reads cached scores only; the Refresh title scores task fetches them.";

    public string Category => "Cover Swapper";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
        _images.MigrateLegacyFolders(plugin.Configuration);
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
