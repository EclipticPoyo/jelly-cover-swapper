using Jellyfin.Data.Enums;
using Jellyfin.Plugin.CoverSwapper.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

public class ContentArtworkSource : ICoverSource
{
    private const int MaxCandidates = 200;

    private readonly ILibraryManager _libraryManager;

    private readonly Func<PluginConfiguration> _config;

    public ContentArtworkSource(ILibraryManager libraryManager, Func<PluginConfiguration> config)
    {
        _libraryManager = libraryManager;
        _config = config;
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

    public static IReadOnlyList<string> Spread(IReadOnlyList<string> sorted, int max)
    {
        if (sorted.Count <= max)
        {
            return sorted;
        }

        return Enumerable.Range(0, max).Select(i => sorted[(int)((long)i * sorted.Count / max)]).ToList();
    }

    public static bool IsAllowed(LibrarySetting library, Guid itemId) => !library.ExcludedItemIds.Contains(itemId);

    /// <summary>The titles shown in the page's skip list (id, name, rating), by name; see SkipListView. Uses the saved settings.</summary>
    public IReadOnlyList<(Guid Id, string Name, float? Rating)> GetTitles(Guid libraryId)
    {
        var cfg = _config();
        var library = cfg.Libraries.FirstOrDefault(l => l.LibraryId == libraryId) ?? new LibrarySetting { LibraryId = libraryId };
        return Items(libraryId).Where(i => IsAllowed(library, i.Id))
            .Select(i => (i.Id, i.Name ?? string.Empty, i.CommunityRating))
            .OrderBy(t => t.Item2, StringComparer.CurrentCultureIgnoreCase)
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
    {
        var types = TypesFor(library);
        if (types.Count == 0)
        {
            return Array.Empty<string>();
        }

        var paths = new List<string>();
        var cfg = _config();
        foreach (var item in Items(library.LibraryId).Where(i => IsAllowed(library, i.Id)))
        {
            foreach (var type in types)
            {
                foreach (var img in item.GetImages(type))
                {
                    if (!string.IsNullOrEmpty(img.Path) && File.Exists(img.Path))
                    {
                        paths.Add(img.Path);
                    }
                }
            }
        }

        return Spread(paths.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToList(), MaxCandidates);
    }
}
