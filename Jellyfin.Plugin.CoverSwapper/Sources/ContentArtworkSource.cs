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

    public static bool IsAllowed(PluginConfiguration cfg, LibrarySetting library, Guid itemId, float? rating, float? criticRating = null)
        => !library.ExcludedItemIds.Contains(itemId) && PassesRatings(cfg, rating, criticRating);

    public static bool PassesRatings(PluginConfiguration cfg, float? rating, float? criticRating)
    {
        if (cfg.MinRating is { } min && !(rating is null ? !cfg.SkipUnrated : rating >= min))
        {
            return false;
        }

        if (cfg.MinCriticRating is { } minCritic && !(criticRating is null ? !cfg.SkipUnrated : criticRating >= minCritic))
        {
            return false;
        }

        return true;
    }

    /// <summary>Keeps the topN highest community-rated titles (unrated last); everything when topN is null or not positive.</summary>
    public static IReadOnlyList<T> TopRated<T>(IEnumerable<T> items, Func<T, float?> rating, int? topN)
    {
        if (topN is not > 0)
        {
            return items.ToList();
        }

        return items.OrderByDescending(i => rating(i) ?? float.MinValue).Take(topN.Value).ToList();
    }

    /// <summary>The titles covers may come from: not skipped, passing the rating minimums, then the top N by rating.</summary>
    public static IReadOnlyList<T> SelectPool<T>(IEnumerable<T> items, PluginConfiguration cfg, LibrarySetting library, Func<T, Guid> id, Func<T, float?> rating, Func<T, float?> critic)
        => TopRated(items.Where(i => IsAllowed(cfg, library, id(i), rating(i), critic(i))), rating, cfg.TopRatedCount);

    /// <summary>What the skip list shows: the pool, plus skipped titles that would otherwise pass (so they can be un-skipped).</summary>
    public static IReadOnlyList<T> SkipListView<T>(IEnumerable<T> items, PluginConfiguration cfg, LibrarySetting library, Func<T, Guid> id, Func<T, float?> rating, Func<T, float?> critic)
    {
        var all = items.ToList();
        var pool = SelectPool(all, cfg, library, id, rating, critic).ToHashSet();
        return all.Where(i => pool.Contains(i) || (library.ExcludedItemIds.Contains(id(i)) && PassesRatings(cfg, rating(i), critic(i)))).ToList();
    }

    /// <summary>The titles shown in the page's skip list (id, name, rating), by name; see SkipListView. Uses the saved settings.</summary>
    public IReadOnlyList<(Guid Id, string Name, float? Rating)> GetTitles(Guid libraryId)
    {
        var cfg = _config();
        var library = cfg.Libraries.FirstOrDefault(l => l.LibraryId == libraryId) ?? new LibrarySetting { LibraryId = libraryId };
        return SkipListView(Items(libraryId), cfg, library, i => i.Id, i => i.CommunityRating, i => i.CriticRating)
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
        foreach (var item in SelectPool(Items(library.LibraryId), cfg, library, i => i.Id, i => i.CommunityRating, i => i.CriticRating))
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
