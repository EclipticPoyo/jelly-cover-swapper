namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>Scores a title from what the caches already hold; never makes a network call.</summary>
public class TitleScorer
{
    private readonly RatingCache _tmdb;
    private readonly AniListCache _aniList;
    private readonly AniListIdMap _map;

    public TitleScorer(RatingCache tmdb, AniListCache aniList, AniListIdMap map)
    {
        _tmdb = tmdb;
        _aniList = aniList;
        _map = map;
    }

    public double? Score(TitleInfo title)
    {
        double? aniList = null;
        if (title.ResolveAniListId(_map) is { } id && _aniList.Get(id) is { Score: { } s })
        {
            aniList = s;
        }

        var tmdb = title.TmdbKey is { } key ? _tmdb.Get(key) : null;
        return TitleScore.Compute(aniList, tmdb, title.CommunityRating, title.IsFavourite);
    }
}
