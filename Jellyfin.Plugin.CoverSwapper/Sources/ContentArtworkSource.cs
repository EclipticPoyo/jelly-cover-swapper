using Jellyfin.Data.Enums;
using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Images;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

public class ContentArtworkSource : ICoverSource
{
    private static readonly ImageType[] AllTypes = { ImageType.Primary, ImageType.Backdrop, ImageType.Thumb, ImageType.Banner };

    private readonly ILibraryManager _libraryManager;

    private readonly Func<PluginConfiguration> _config;

    private readonly TitleScorer _scorer;

    private readonly Func<BaseItem, bool> _isFavourite;

    private readonly Random _rng = new();

    public ContentArtworkSource(ILibraryManager libraryManager, Func<PluginConfiguration> config, TitleScorer scorer, Func<BaseItem, bool> isFavourite)
    {
        _libraryManager = libraryManager;
        _config = config;
        _scorer = scorer;
        _isFavourite = isFavourite;
    }

    public static IReadOnlyList<ImageType> TypesFor(LibrarySetting library)
    {
        var types = new List<ImageType>();
        if (library.UsePosters) { types.Add(ImageType.Primary); }
        if (library.UseBackdrops) { types.Add(ImageType.Backdrop); }
        if (library.UseThumbs) { types.Add(ImageType.Thumb); }
        if (library.UseBanners) { types.Add(ImageType.Banner); }
        return types;
    }

    private TitleInfo ToInfo(BaseItem item)
    {
        var images = new Dictionary<ImageType, IReadOnlyList<string>>();
        foreach (var type in AllTypes)
        {
            images[type] = item.GetImages(type).Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p) && File.Exists(p)).ToList();
        }

        var kind = item switch
        {
            MediaBrowser.Controller.Entities.Movies.Movie => TitleKind.Movie,
            MediaBrowser.Controller.Entities.TV.Series => TitleKind.Series,
            _ => TitleKind.Other,
        };

        return new TitleInfo(
            item.Id,
            item.Name ?? string.Empty,
            kind,
            ProviderIds.FirstInt(item.GetProviderId, "AniList"),
            ProviderIds.FirstInt(item.GetProviderId, "AniDB"),
            ProviderIds.FirstInt(item.GetProviderId, "MyAnimeList", "Mal"),
            ProviderIds.First(item.GetProviderId, nameof(MetadataProvider.Tmdb), "TheMovieDb"),
            item.CommunityRating,
            _isFavourite(item),
            images,
            ProviderIds.First(item.GetProviderId, nameof(MetadataProvider.Imdb)));
    }

    public IReadOnlyList<TitleInfo> LibraryTitles(Guid libraryId) => Items(libraryId).DistinctBy(i => i.Id).Select(ToInfo).ToList();

    /// <summary>Every title in the library with its score, where the score came from and why it is or is not used, by name. Saved settings, except bestPercent and minScore (when given) which preview unsaved input.</summary>
    public IReadOnlyList<(Guid Id, string Name, double? Score, TitleStatus Status, string Source, bool AutoUsed)> GetTitles(Guid libraryId, int? bestPercent = null, double? minScore = null)
    {
        var library = _config().Libraries.FirstOrDefault(l => l.LibraryId == libraryId) ?? new LibrarySetting { LibraryId = libraryId };
        var titles = LibraryTitles(libraryId);
        var details = titles.ToDictionary(t => t.Id, _scorer.Explain);
        return CandidateBuilder.Overview(titles, library.WithPreview(bestPercent, minScore), t => details[t.Id].Score, ImageUsability.IsUsable)
            .Select(r => (r.Title.Id, r.Title.Name, r.Score, r.Status, details[r.Title.Id].Source, r.AutoUsed))
            .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private IEnumerable<BaseItem> Items(Guid libraryId)
    {
        var folder = _libraryManager.GetItemById(libraryId);
        if (folder is null)
        {
            return Array.Empty<BaseItem>();
        }

        var query = new InternalItemsQuery
        {
            Recursive = true,
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.MusicAlbum, BaseItemKind.Book, BaseItemKind.BoxSet },
            Limit = 5000,
        };

        // The parents overload expands a CollectionFolder into its physical folders (TopParentIds).
        return _libraryManager.GetItemList(query, new List<BaseItem> { folder });
    }

    public IReadOnlyList<string> GetCandidates(LibrarySetting library)
        => CandidateBuilder.Build(LibraryTitles(library.LibraryId), library, _scorer.Score, ImageUsability.IsUsable, _rng);
}
