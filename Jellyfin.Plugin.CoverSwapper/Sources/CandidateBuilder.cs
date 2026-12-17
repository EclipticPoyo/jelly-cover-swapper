using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

/// <summary>Why a title does or does not supply covers.</summary>
public enum TitleStatus
{
    Used,
    Blacklisted,
    NoArt,
    Unscored,
    BelowMinimum,
    OutsideTop,
    Whitelisted,
}

/// <summary>Chooses which titles may supply covers and hands back one image path per title.</summary>
public static class CandidateBuilder
{
    // Titles with usable art, then those at or above the minimum score, then the best X% of those; whitelisted titles skip both cutoffs.
    private static (List<(TitleInfo Title, List<string> Paths)> WithArt, List<(TitleInfo Title, List<string> Paths)> Eligible, IReadOnlyList<(TitleInfo Title, List<string> Paths)> Kept) Rank(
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

        var blacklisted = library.BlacklistedItemIds.ToHashSet();
        var whitelisted = library.WhitelistedItemIds.ToHashSet();
        var ranked = withArt.Where(x => !whitelisted.Contains(x.Title.Id)).ToList();
        var eligible = library.MinScore is { } min
            ? ranked.Where(x => score(x.Title) is { } sc && sc >= min).ToList()
            : ranked;
        var kept = BestOf.Select(eligible, library.BestPercent, x => x.Title.Id, x => score(x.Title), blacklisted)
            .Concat(withArt.Where(x => whitelisted.Contains(x.Title.Id) && !blacklisted.Contains(x.Title.Id)))
            .ToList();
        return (withArt, eligible, kept);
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

    /// <summary>Every title with its score, the reason it is or is not used, and whether it would be used with no whitelist or blacklist (AutoUsed).</summary>
    public static IReadOnlyList<(TitleInfo Title, double? Score, TitleStatus Status, bool AutoUsed)> Overview(IReadOnlyList<TitleInfo> titles, LibrarySetting library, Func<TitleInfo, double?> score, Func<string, ImageType, bool> usable)
    {
        var (withArt, eligible, kept) = Rank(titles, library, score, usable);
        var blacklisted = library.BlacklistedItemIds.ToHashSet();
        var hasArt = withArt.Select(x => x.Title.Id).ToHashSet();
        var isEligible = eligible.Select(x => x.Title.Id).ToHashSet();
        var used = kept.Select(x => x.Title.Id).ToHashSet();
        var whitelisted = library.WhitelistedItemIds.ToHashSet();
        var plain = (LibrarySetting)library.WithPreview(null, null);
        plain.BlacklistedItemIds = new List<Guid>();
        plain.WhitelistedItemIds = new List<Guid>();
        var autoUsed = Rank(titles, plain, score, usable).Kept.Select(x => x.Title.Id).ToHashSet();
        var ranking = library.BestPercent > 0 || library.MinScore is not null;
        return titles.Select(t =>
        {
            var sc = score(t);
            var status = blacklisted.Contains(t.Id) ? TitleStatus.Blacklisted
                : !hasArt.Contains(t.Id) ? TitleStatus.NoArt
                : used.Contains(t.Id) ? (whitelisted.Contains(t.Id) ? TitleStatus.Whitelisted : TitleStatus.Used)
                : sc is null && ranking ? TitleStatus.Unscored
                : !isEligible.Contains(t.Id) ? TitleStatus.BelowMinimum
                : TitleStatus.OutsideTop;
            return (t, sc, status, autoUsed.Contains(t.Id));
        }).ToList();
    }
}
