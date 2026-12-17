using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Images;
using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Scoring;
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
        serviceCollection.AddSingleton(_ => new RatingCache(Plugin.Instance!.DataFolderPath));
        serviceCollection.AddSingleton(_ => new AniListCache(Plugin.Instance!.DataFolderPath));
        serviceCollection.AddSingleton(sp => new AniListIdMap(Plugin.Instance!.DataFolderPath, sp.GetRequiredService<IHttpClientFactory>().CreateClient("CoverSwapper")));
        serviceCollection.AddSingleton(sp => new TmdbClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("CoverSwapper")));
        serviceCollection.AddSingleton(sp => new AniListClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("CoverSwapper")));
        serviceCollection.AddSingleton(_ => new ImdbCache(Plugin.Instance!.DataFolderPath));
        serviceCollection.AddSingleton(sp => new OmdbClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("CoverSwapper")));
        serviceCollection.AddSingleton(sp => new TitleScorer(sp.GetRequiredService<RatingCache>(), sp.GetRequiredService<AniListCache>(), sp.GetRequiredService<AniListIdMap>(), sp.GetRequiredService<ImdbCache>()));
        serviceCollection.AddSingleton(sp => new RatingsRefresher(
            sp.GetRequiredService<RatingCache>(),
            sp.GetRequiredService<TmdbClient>(),
            sp.GetRequiredService<AniListCache>(),
            sp.GetRequiredService<AniListClient>(),
            sp.GetRequiredService<AniListIdMap>(),
            sp.GetRequiredService<ILogger<RatingsRefresher>>(),
            null,
            sp.GetRequiredService<ImdbCache>(),
            sp.GetRequiredService<OmdbClient>()));
        serviceCollection.AddHttpClient("CoverSwapper", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(30);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("CoverSwapper");
        });
        serviceCollection.AddSingleton(sp =>
        {
            var users = sp.GetRequiredService<IUserManager>();
            var data = sp.GetRequiredService<IUserDataManager>();
            return new ContentArtworkSource(
                sp.GetRequiredService<ILibraryManager>(),
                () => Plugin.Instance!.Configuration,
                sp.GetRequiredService<TitleScorer>(),
                item => users.GetUsers().Any(u => data.GetUserData(u, item)?.IsFavorite == true));
        });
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
        serviceCollection.AddSingleton<IScheduledTask, RefreshScoresTask>();
    }
}
