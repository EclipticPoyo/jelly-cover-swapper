using Jellyfin.Plugin.CoverSwapper.Services;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.CoverSwapper.Tasks;

public class RotateCoversTask : IScheduledTask
{
    private readonly CoverRotator _rotator;

    public RotateCoversTask(CoverRotator rotator) => _rotator = rotator;

    public string Name => "Rotate library covers";

    public string Key => "CoverSwapperRotate";

    public string Description => "Replaces each enabled library's cover image with the next one from its source.";

    public string Category => "Cover Swapper";

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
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
