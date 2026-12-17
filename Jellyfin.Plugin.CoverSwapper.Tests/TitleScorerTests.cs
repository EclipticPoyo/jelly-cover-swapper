using System.Net;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TitleScorerTests : TempDirTests
{
    private readonly RatingCache _tmdb;
    private readonly AniListCache _aniList;
    private readonly AniListIdMap _map;
    private readonly TitleScorer _scorer;

    public TitleScorerTests()
    {
        _tmdb = new RatingCache(Dir);
        _aniList = new AniListCache(Dir);
        var http = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """[{"anidb_id":1,"anilist_id":10,"mal_id":100}]""") };
        _map = new AniListIdMap(Dir, http.Client());
        _map.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
        _scorer = new TitleScorer(_tmdb, _aniList, _map);
    }

    private static TitleInfo T(TitleKind kind = TitleKind.Series, int? aniList = null, int? aniDb = null, string? tmdb = null, float? community = null, bool fav = false)
        => new(Guid.NewGuid(), "t", kind, aniList, aniDb, null, tmdb, community, fav, new Dictionary<ImageType, IReadOnlyList<string>>());

    [Fact]
    public void Anime_WithAniListId_UsesCachedScore()
    {
        _aniList.Set(10, new AniListEntry(8.4, DateTime.UtcNow));
        Assert.Equal(8.4, _scorer.Score(T(aniList: 10))!.Value, 3);
    }

    [Fact]
    public void Anime_WithOnlyAniDbId_GoesThroughTheMap()
    {
        _aniList.Set(10, new AniListEntry(9.0, DateTime.UtcNow));
        Assert.Equal(9.0, _scorer.Score(T(aniDb: 1))!.Value, 3);
    }

    [Fact]
    public void Anime_WithoutAniListScore_FallsToTmdbThenCommunity()
    {
        _aniList.Set(11, new AniListEntry(null, DateTime.UtcNow));
        _tmdb.Set("tv:5", new TmdbRating(7.5, 900, DateTime.UtcNow));
        Assert.Equal((900 * 7.5 + 1000 * 6.0) / 1900, _scorer.Score(T(aniList: 11, tmdb: "5"))!.Value, 3);
        Assert.Equal(6.1, _scorer.Score(T(aniList: 11, community: 6.1f))!.Value, 3);
    }

    [Fact]
    public void Movie_WithCachedTmdb_IsVoteWeighted()
    {
        _tmdb.Set("movie:603", new TmdbRating(9.2, 400, DateTime.UtcNow));
        Assert.InRange(_scorer.Score(T(TitleKind.Movie, tmdb: "603"))!.Value, 6.8, 7.0);
    }

    [Fact]
    public void Series_WithNoData_UsesCommunity_OrIsUnscored()
    {
        Assert.Equal(7.0, _scorer.Score(T(community: 7f))!.Value, 3);
        Assert.Null(_scorer.Score(T()));
    }

    [Fact]
    public void Favourite_AddsOne()
        => Assert.Equal(8.0, _scorer.Score(T(community: 7f, fav: true))!.Value, 3);
}

public class ScoreExplanationTests : TempDirTests
{
    private readonly RatingCache _tmdb;
    private readonly AniListCache _aniList;
    private readonly TitleScorer _scorer;

    public ScoreExplanationTests()
    {
        _tmdb = new RatingCache(Dir);
        _aniList = new AniListCache(Dir);
        var http = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """[{"anidb_id":1,"anilist_id":10,"mal_id":100}]""") };
        var map = new AniListIdMap(Dir, http.Client());
        map.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
        _scorer = new TitleScorer(_tmdb, _aniList, map);
    }

    private static TitleInfo T(TitleKind kind = TitleKind.Series, int? aniList = null, int? aniDb = null, string? tmdb = null, float? community = null, bool fav = false)
        => new(Guid.NewGuid(), "t", kind, aniList, aniDb, null, tmdb, community, fav, new Dictionary<ImageType, IReadOnlyList<string>>());

    [Fact]
    public void AniListScore_NamesTheAniListId()
    {
        _aniList.Set(10, new AniListEntry(7.8, DateTime.UtcNow));
        var d = _scorer.Explain(T(aniDb: 1));
        Assert.Equal(7.8, d.Score!.Value, 3);
        Assert.Equal("AniList #10", d.Source);
    }

    [Fact]
    public void AnimeNotFetchedYet_SaysSo()
        => Assert.Contains("not fetched", _scorer.Explain(T(aniDb: 1)).Source);

    [Fact]
    public void AnimeWithUnmappedAniDbId_SaysNoMatch()
        => Assert.Contains("no AniList match", _scorer.Explain(T(aniDb: 999, community: 6.5f)).Source);

    [Fact]
    public void AnimeFallingBackToCommunity_ShowsBothFacts()
    {
        var d = _scorer.Explain(T(aniDb: 1, community: 6.5f));
        Assert.Equal(6.5, d.Score!.Value, 3);
        Assert.Contains("Jellyfin rating", d.Source);
        Assert.Contains("not fetched", d.Source);
    }

    [Fact]
    public void Tmdb_ShowsAverageAndVotes()
    {
        _tmdb.Set("movie:7", new TmdbRating(9.2, 12, DateTime.UtcNow));
        Assert.Contains("TMDB 9.2 from 12 votes", _scorer.Explain(T(TitleKind.Movie, tmdb: "7")).Source);
    }

    [Fact]
    public void NothingKnown_SaysNoScoreData()
    {
        var d = _scorer.Explain(T());
        Assert.Null(d.Score);
        Assert.Equal("no score data", d.Source);
    }

    [Fact]
    public void Favourite_IsMentioned_AndScoreMatchesScore()
    {
        var t = T(community: 7f, fav: true);
        var d = _scorer.Explain(t);
        Assert.Contains("favourite", d.Source);
        Assert.Equal(_scorer.Score(t), d.Score);
    }
}
