namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public record TmdbRating(double Average, int Votes, DateTime Fetched);

/// <summary>A 0-10 score per title: AniList as is, else vote-weighted IMDb, else vote-weighted TMDB, else the community rating; favourites get a bonus.</summary>
public static class TitleScore
{
    // A rating with few votes is pulled toward this anchor; the pull is worth this many votes (TMDB users are noisy, so it is large).
    public const double AnchorScore = 6.0;
    public const double TmdbPriorVotes = 1000;
    public const double ImdbPriorVotes = 100;
    public const double FavouriteBonus = 1.0;

    public static double? Compute(double? aniList, TmdbRating? tmdb, float? community, bool favourite, ImdbRating? imdb = null)
    {
        double? score;
        if (aniList is { } a)
        {
            score = a;
        }
        else if (imdb is { Votes: > 0 } i)
        {
            score = Weighted(i.Rating, i.Votes, ImdbPriorVotes);
        }
        else if (tmdb is { Votes: > 0 } t)
        {
            score = Weighted(t.Average, t.Votes, TmdbPriorVotes);
        }
        else
        {
            score = community;
        }

        if (favourite)
        {
            score = Math.Min(10, (score ?? 6.5) + FavouriteBonus);
        }

        return score;
    }

    /// <summary>Bayesian weighted rating: few votes pull the score toward the anchor, many votes leave it alone.</summary>
    private static double Weighted(double rating, int votes, double priorVotes)
        => (votes * rating + priorVotes * AnchorScore) / (votes + priorVotes);
}
