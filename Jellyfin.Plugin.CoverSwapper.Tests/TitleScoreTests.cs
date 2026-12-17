using Jellyfin.Plugin.CoverSwapper.Scoring;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TitleScoreTests
{
    private static TmdbRating T(double avg, int votes) => new(avg, votes, DateTime.UtcNow);

    [Fact]
    public void AniList_IsUsedAsIs_AheadOfTmdbAndCommunity()
        => Assert.Equal(8.4, TitleScore.Compute(8.4, T(7, 100000), 5f, false)!.Value, 3);

    [Fact]
    public void Tmdb_FewVotesPullTowardPrior()
    {
        Assert.InRange(TitleScore.Compute(null, T(9.2, 400), null, false)!.Value, 6.8, 7.0);
        Assert.InRange(TitleScore.Compute(null, T(10, 1), null, false)!.Value, 6.0, 6.01);
        Assert.InRange(TitleScore.Compute(null, T(8.6, 500_000), null, false)!.Value, 8.59, 8.6);
    }

    [Fact]
    public void Tmdb_ZeroVotes_FallsToCommunity()
        => Assert.Equal(7.4, TitleScore.Compute(null, T(0, 0), 7.4f, false)!.Value, 3);

    [Fact]
    public void Community_UsedWhenNothingElse()
        => Assert.Equal(6.1, TitleScore.Compute(null, null, 6.1f, false)!.Value, 3);

    [Fact]
    public void Nothing_IsNull()
        => Assert.Null(TitleScore.Compute(null, null, null, false));

    [Fact]
    public void Favourite_AddsOne_CapsAtTen_RescuesUnscored()
    {
        Assert.Equal(8.4, TitleScore.Compute(null, null, 7.4f, true)!.Value, 3);
        Assert.Equal(10, TitleScore.Compute(null, null, 9.8f, true)!.Value, 3);
        Assert.Equal(7.5, TitleScore.Compute(null, null, null, true)!.Value, 3);
    }
}
