using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public enum TitleKind
{
    Movie,
    Series,
    Other,
}

/// <summary>What scoring and candidate picking need to know about a library title, independent of Jellyfin's item classes.</summary>
public record TitleInfo(
    Guid Id,
    string Name,
    TitleKind Kind,
    int? AniListId,
    int? AniDbId,
    int? MalId,
    string? TmdbId,
    float? CommunityRating,
    bool IsFavourite,
    IReadOnlyDictionary<ImageType, IReadOnlyList<string>> Images,
    string? ImdbId = null)
{
    /// <summary>The cache key for a title TMDB can rate (movies and series with a TMDB id); null for anything else.</summary>
    public string? TmdbKey => string.IsNullOrWhiteSpace(TmdbId)
        ? null
        : Kind switch
        {
            TitleKind.Movie => RatingCache.Key("movie", TmdbId),
            TitleKind.Series => RatingCache.Key("tv", TmdbId),
            _ => null,
        };

    /// <summary>The IMDb id (tt1234567) for movies and series; null for anything else or a malformed id.</summary>
    public string? ImdbKey => Kind is TitleKind.Movie or TitleKind.Series && ImdbId is { } id && System.Text.RegularExpressions.Regex.IsMatch(id.Trim(), @"^tt[0-9]+$") ? id.Trim() : null;

    public int? ResolveAniListId(AniListIdMap map) => AniListId ?? map.Resolve(AniDbId, MalId);
}
