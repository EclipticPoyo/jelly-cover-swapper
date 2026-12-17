namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public record TmdbRating(double Average, int Votes, DateTime Fetched);

/// <summary>A 0-10 score per title: AniList as is, else IMDb as is, else vote-weighted TMDB, else the community rating; favourites get a bonus.</summary>
public static class TitleScore
{
    public const double TmdbPriorMean = 6.5;
    public const double TmdbPriorVotes = 500;
    public const double FavouriteBonus = 1.0;
    public const int ImdbMinVotes = 500;
    public const int TmdbMinVotes = 300;

    public static double? Compute(double? aniList, TmdbRating? tmdb, float? community, bool favourite, ImdbRating? imdb = null)
    {
        double? score;
        if (aniList is { } a)
        {
            score = a;
        }
        else if (imdb is { } i && i.Votes >= ImdbMinVotes)
        {
            score = i.Rating;
        }
        else if (tmdb is { } t && t.Votes >= TmdbMinVotes)
        {
            // Bayesian average: few votes pull the score toward the prior, many votes leave it alone.
            score = (t.Votes * t.Average + TmdbPriorVotes * TmdbPriorMean) / (t.Votes + TmdbPriorVotes);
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
