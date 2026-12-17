using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Services;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Jellyfin.Plugin.CoverSwapper.Tasks;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<ContentArtworkSource>();
        serviceCollection.AddSingleton<FolderSource>();
        serviceCollection.AddSingleton<ICoverApplier, CoverApplier>();
        serviceCollection.AddSingleton(sp =>
            new CoverRotator(
                sp.GetRequiredService<ICoverApplier>(),
                kind => kind == SourceKind.Folder
                    ? sp.GetRequiredService<FolderSource>()
                    : sp.GetRequiredService<ContentArtworkSource>(),
                sp.GetRequiredService<ILogger<CoverRotator>>(),
                new Random()));
        serviceCollection.AddSingleton<IScheduledTask, RotateCoversTask>();
    }
}
