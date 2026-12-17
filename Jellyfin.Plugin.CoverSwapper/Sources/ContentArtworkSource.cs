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

    public ContentArtworkSource(ILibraryManager libraryManager) => _libraryManager = libraryManager;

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

    public IReadOnlyList<string> GetCandidates(LibrarySetting library)
    {
        // Items inside a library: query by ancestor (the library folder), recursive.
        var types = TypesFor(library);
        if (types.Count == 0)
        {
            return Array.Empty<string>();
        }

        var folder = _libraryManager.GetItemById(library.LibraryId);
        if (folder is null)
        {
            return Array.Empty<string>();
        }

        var query = new InternalItemsQuery
        {
            Recursive = true,
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.MusicAlbum, BaseItemKind.Book, BaseItemKind.BoxSet },
            Limit = 5000,
        };

        var paths = new List<string>();
        // The parents overload expands a CollectionFolder into its physical folders (TopParentIds).
        foreach (var item in _libraryManager.GetItemList(query, new List<BaseItem> { folder }))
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
