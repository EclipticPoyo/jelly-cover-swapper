using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

/// <summary>Chooses which titles may supply covers and hands back one image path per title.</summary>
public static class CandidateBuilder
{
    // Titles with at least one usable image of the library's chosen types, then the best X% of those.
    private static (List<(TitleInfo Title, List<string> Paths)> All, IReadOnlyList<(TitleInfo Title, List<string> Paths)> Kept) Rank(
        IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable)
    {
        var types = ContentArtworkSource.TypesFor(library);
        var withArt = new List<(TitleInfo Title, List<string> Paths)>();
        foreach (var t in titles)
        {
            var paths = types
                .SelectMany(type => (t.Images.GetValueOrDefault(type) ?? Array.Empty<string>()).Where(p => usable(p, type)))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
            if (paths.Count > 0)
            {
                withArt.Add((t, paths));
            }
        }

        var excluded = library.ExcludedItemIds.ToHashSet();
        var kept = BestOf.Select(withArt, library.BestPercent, x => x.Title.Id, x => score(x.Title), excluded);
        return (withArt, kept);
    }

    /// <summary>One path per kept title, ordered by title id. With several titles, the one that owns the library's last image keeps that exact path (so it is not picked twice running); any other title offers a random usable image. A lone title rotates among its own other images.</summary>
    public static IReadOnlyList<string> Build(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable, Random rng)
    {
        var kept = Rank(titles, library, score, usable).Kept.OrderBy(x => x.Title.Id).ToList();
        var last = library.LastImagePath;
        return kept.Select(x =>
        {
            var owns = last is not null && x.Paths.Contains(last, StringComparer.Ordinal);
            if (owns && kept.Count > 1)
            {
                return last!;
            }

            var choices = owns && x.Paths.Count > 1 ? x.Paths.Where(p => !string.Equals(p, last, StringComparison.Ordinal)).ToList() : x.Paths;
            return choices[rng.Next(choices.Count)];
        }).ToList();
    }

    /// <summary>Every title with its score and whether it is in the best X% (skipped titles and titles without usable art are not).</summary>
    public static IReadOnlyList<(TitleInfo Title, double? Score, bool InBest)> Overview(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable)
    {
        var best = Rank(titles, library, score, usable).Kept.Select(x => x.Title.Id).ToHashSet();
        return titles.Select(t => (t, score(t), best.Contains(t.Id))).ToList();
    }
}
