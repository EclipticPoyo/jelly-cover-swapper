using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Images;
using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Services;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Jellyfin.Plugin.CoverSwapper.Tasks;
using Jellyfin.Plugin.CoverSwapper.Templates;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton(sp => new ContentArtworkSource(sp.GetRequiredService<ILibraryManager>(), () => Plugin.Instance!.Configuration));
        serviceCollection.AddSingleton(sp => new ImageStore(Plugin.Instance!.DataFolderPath, sp.GetRequiredService<ILogger<ImageStore>>()));
        serviceCollection.AddSingleton<UploadedSource>();
        serviceCollection.AddSingleton<ICoverApplier, CoverApplier>();
        serviceCollection.AddSingleton<ICoverCompositor, CoverCompositor>();
        serviceCollection.AddSingleton(_ => new TemplateStore(Plugin.Instance!.DataFolderPath));
        serviceCollection.AddSingleton<TemplateService>();
        serviceCollection.AddSingleton(sp =>
            new CoverRotator(
                sp.GetRequiredService<ICoverApplier>(),
                kind => kind == SourceKind.Folder
                    ? sp.GetRequiredService<UploadedSource>()
                    : sp.GetRequiredService<ContentArtworkSource>(),
                sp.GetRequiredService<ILogger<CoverRotator>>(),
                new Random(),
                sp.GetRequiredService<ICoverCompositor>(),
                () => sp.GetRequiredService<TemplateStore>().Load(),
                id => sp.GetRequiredService<ILibraryManager>().GetItemById(id)?.Name,
                Path.Combine(Plugin.Instance!.DataFolderPath, "composites")));
        serviceCollection.AddSingleton<IScheduledTask, RotateCoversTask>();
    }
}
