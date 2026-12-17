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

    public IReadOnlyList<string> GetCandidates(LibrarySetting library)
    {
        // Items inside a library: query by ancestor (the library folder), recursive.
        var query = new InternalItemsQuery
        {
            AncestorIds = new[] { library.LibraryId },
            Recursive = true,
            IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Series, BaseItemKind.MusicAlbum, BaseItemKind.Book, BaseItemKind.BoxSet },
            Limit = 1000,
        };

        var paths = new List<string>();
        foreach (var item in _libraryManager.GetItemList(query))
        {
            foreach (var type in new[] { ImageType.Primary, ImageType.Backdrop })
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

        return paths.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).Take(MaxCandidates).ToList();
    }
}
