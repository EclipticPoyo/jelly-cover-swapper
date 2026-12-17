namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public record TmdbRating(double Average, int Votes, DateTime Fetched);

/// <summary>A 0-10 score per title: AniList as is, else vote-weighted TMDB, else the community rating; favourites get a bonus.</summary>
public static class TitleScore
{
    public const double TmdbPriorMean = 6.5;
    public const double TmdbPriorVotes = 500;
    public const double FavouriteBonus = 1.0;

    public static double? Compute(double? aniList, TmdbRating? tmdb, float? community, bool favourite)
    {
        double? score;
        if (aniList is { } a)
        {
            score = a;
        }
        else if (tmdb is { Votes: > 0 })
        {
            // Bayesian average: few votes pull the score toward the prior, many votes leave it alone.
            score = (tmdb.Votes * tmdb.Average + TmdbPriorVotes * TmdbPriorMean) / (tmdb.Votes + TmdbPriorVotes);
        }
        else
        {
            score = community;
        }

        if (favourite)
        {
            score = Math.Min(10, (score ?? TmdbPriorMean) + FavouriteBonus);
        }

        return score;
    }
}
