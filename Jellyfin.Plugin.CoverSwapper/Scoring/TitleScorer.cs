namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>Scores a title from what the caches already hold; never makes a network call.</summary>
public class TitleScorer
{
    private readonly RatingCache _tmdb;
    private readonly AniListCache _aniList;
    private readonly AniListIdMap _map;
    private readonly ImdbCache? _imdb;

    public TitleScorer(RatingCache tmdb, AniListCache aniList, AniListIdMap map, ImdbCache? imdb = null)
    {
        _tmdb = tmdb;
        _aniList = aniList;
        _map = map;
        _imdb = imdb;
    }

    /// <summary>A score and where it came from, for showing next to each title.</summary>
    public record Detail(double? Score, string Source);

    public double? Score(TitleInfo title) => Explain(title).Score;

    public Detail Explain(TitleInfo title)
    {
        double? aniList = null;
        var aniListId = title.ResolveAniListId(_map);
        var entry = aniListId is { } id ? _aniList.Get(id) : null;
        if (entry is { Score: { } s })
        {
            aniList = s;
        }

        var tmdb = title.TmdbKey is { } key ? _tmdb.Get(key) : null;
        var imdb = title.ImdbKey is { } ik ? _imdb?.Get(ik) : null;
        var score = TitleScore.Compute(aniList, tmdb, title.CommunityRating, title.IsFavourite, imdb);

        string basis;
        if (aniList is not null)
        {
            basis = $"AniList #{aniListId}";
        }
        else if (imdb is { } i && i.Votes >= TitleScore.ImdbMinVotes)
        {
            basis = $"IMDb {i.Rating:0.0} from {i.Votes} votes";
        }
        else if (tmdb is { Votes: > 0 })
        {
            basis = $"TMDB {tmdb.Average:0.0} from {tmdb.Votes} votes";
        }
        else if (title.CommunityRating is not null)
        {
            basis = "Jellyfin rating";
        }
        else
        {
            basis = "no score data";
        }

        var hasAnimeId = title.AniListId is not null || title.AniDbId is not null || title.MalId is not null;
        string? note = null;
        if (aniList is null && hasAnimeId)
        {
            note = aniListId is null ? "no AniList match" : entry is null ? "AniList not fetched yet" : "AniList has no score";
        }

        var text = note is null ? basis : basis == "no score data" ? note : $"{basis}; {note}";
        return new Detail(score, title.IsFavourite ? text + " + favourite" : text);
    }
}
