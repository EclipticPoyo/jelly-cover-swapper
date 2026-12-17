using System.Net;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ImdbTests : TempDirTests
{
    private static ImdbRating I(double r, int votes, DateTime? fetched = null) => new(r, votes, fetched ?? DateTime.UtcNow);

    private static TmdbRating T(double avg, int votes) => new(avg, votes, DateTime.UtcNow);

    private static TitleInfo Show(string? imdb, string? tmdb = null, TitleKind kind = TitleKind.Series)
        => new(Guid.NewGuid(), "Top Gear", kind, null, null, null, tmdb, null, false, new Dictionary<ImageType, IReadOnlyList<string>>(), imdb);

    [Fact]
    public void Cache_RoundTripsAndTracksFreshness_AndCorruptFileLoadsEmpty()
    {
        var c = new ImdbCache(Dir);
        Assert.False(c.IsFresh("tt1", DateTime.UtcNow));
        c.Set("tt1", I(8.7, 90000, DateTime.UtcNow.AddDays(-31)));
        Assert.False(c.IsFresh("tt1", DateTime.UtcNow));
        c.Set("tt1", I(8.7, 90000));
        c.Save();
        Assert.True(new ImdbCache(Dir).IsFresh("tt1", DateTime.UtcNow));
        File.WriteAllText(Path.Combine(Dir, "imdb-ratings.json"), "{nope");
        Assert.Null(new ImdbCache(Dir).Get("tt1"));
    }

    [Fact]
    public async Task Client_ParsesRatingAndVotes_AndSendsKeyAndId()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """{"imdbRating":"8.7","imdbVotes":"1,234,567","Response":"True"}""") };
        var r = await new OmdbClient(h.Client()).FetchAsync("tt0163507", "k3y", CancellationToken.None);
        Assert.Equal((8.7, 1234567), (r!.Rating, r.Votes));
        var url = h.Calls[0].Uri.ToString();
        Assert.Contains("i=tt0163507", url);
        Assert.Contains("apikey=k3y", url);
    }

    [Fact]
    public async Task Client_NoRatingIsNull_BadKeyAndDailyLimitThrow()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """{"imdbRating":"N/A","imdbVotes":"N/A","Response":"True"}""") };
        var client = new OmdbClient(h.Client());
        Assert.Null(await client.FetchAsync("tt1", "k", CancellationToken.None));
        h.Respond = (_, _) => (HttpStatusCode.OK, """{"Response":"False","Error":"Incorrect IMDb ID."}""");
        Assert.Null(await client.FetchAsync("tt1", "k", CancellationToken.None));
        h.Respond = (_, _) => (HttpStatusCode.Unauthorized, """{"Response":"False","Error":"Invalid API key!"}""");
        await Assert.ThrowsAsync<OmdbAuthException>(() => client.FetchAsync("tt1", "k", CancellationToken.None));
        h.Respond = (_, _) => (HttpStatusCode.Unauthorized, """{"Response":"False","Error":"Request limit reached!"}""");
        await Assert.ThrowsAsync<OmdbLimitException>(() => client.FetchAsync("tt1", "k", CancellationToken.None));
    }

    [Fact]
    public void Score_ImdbIsUsedAsIs_AheadOfTmdb_ButBehindAniList()
    {
        Assert.InRange(TitleScore.Compute(null, T(7.1, 9000), null, false, I(8.7, 90000))!.Value, 8.69, 8.70);
        Assert.Equal(8.4, TitleScore.Compute(8.4, T(7.1, 9000), null, false, I(8.7, 90000))!.Value, 3);
    }

    [Fact]
    public void Score_ImdbWithFewVotes_IsPulledTowardTheAnchor_NotDropped()
    {
        Assert.InRange(TitleScore.Compute(null, null, null, false, I(10, 1))!.Value, 6.0, 6.1);
        Assert.InRange(TitleScore.Compute(null, null, null, false, I(9.0, 100))!.Value, 7.4, 7.6);
    }

    [Fact]
    public void Score_ImdbWithNoVotes_FallsBackToTmdb()
    {
        var s = TitleScore.Compute(null, T(7.0, 100000), null, false, I(0, 0))!.Value;
        Assert.InRange(s, 6.98, 7.0);
    }

    [Fact]
    public void Score_TmdbWithFewVotes_IsPulledHard_NotDropped()
    {
        Assert.InRange(TitleScore.Compute(null, T(10, 20), 4f, false)!.Value, 6.0, 6.2);
        Assert.InRange(TitleScore.Compute(null, T(9.0, 1000), null, false)!.Value, 7.4, 7.6);
        Assert.InRange(TitleScore.Compute(null, T(8.0, 50000), null, false)!.Value, 7.95, 8.0);
    }

    [Fact]
    public void TitleInfo_ImdbKey_OnlyForMoviesAndSeriesWithAWellFormedId()
    {
        Assert.Equal("tt0163507", Show("tt0163507").ImdbKey);
        Assert.Equal("tt1", Show("tt1", kind: TitleKind.Movie).ImdbKey);
        Assert.Null(Show("tt1", kind: TitleKind.Other).ImdbKey);
        Assert.Null(Show("nm123").ImdbKey);
        Assert.Null(Show(null).ImdbKey);
        Assert.Null(Show("  ").ImdbKey);
    }

    [Fact]
    public void Scorer_UsesCachedImdb_AndLabelsIt()
    {
        var imdb = new ImdbCache(Dir);
        imdb.Set("tt0163507", I(8.7, 90000));
        var map = new AniListIdMap(Dir, new FakeHttp().Client());
        var scorer = new TitleScorer(new RatingCache(Dir), new AniListCache(Dir), map, imdb);
        var d = scorer.Explain(Show("tt0163507", "1"));
        Assert.InRange(d.Score!.Value, 8.69, 8.70);
        Assert.StartsWith("IMDb 8.7 from 90000 votes", d.Source);
    }

    [Fact]
    public async Task Refresher_FetchesStaleImdb_OnlyWithAKey_AndCachesIt()
    {
        var http = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """{"imdbRating":"8.1","imdbVotes":"2,000","Response":"True"}""") };
        var imdb = new ImdbCache(Dir);
        var r = Refresher(http, imdb);
        imdb.Set("tt2", I(7, 9000));
        await r.RefreshAsync(new[] { Show("tt1"), Show("tt2") }, null, CancellationToken.None, "omdb");
        Assert.Equal(1, http.CallsTo("omdbapi"));
        Assert.Equal(2000, new ImdbCache(Dir).Get("tt1")!.Votes);

        await r.RefreshAsync(new[] { Show("tt3") }, null, CancellationToken.None, " ");
        Assert.Equal(1, http.CallsTo("omdbapi"));
    }

    [Fact]
    public async Task Refresher_DailyLimit_KeepsWhatItGot_AndStopsAsking()
    {
        var calls = 0;
        var http = new FakeHttp
        {
            Respond = (_, _) => ++calls <= 1
                ? (HttpStatusCode.OK, """{"imdbRating":"8.1","imdbVotes":"2,000","Response":"True"}""")
                : (HttpStatusCode.Unauthorized, """{"Response":"False","Error":"Request limit reached!"}"""),
        };
        var imdb = new ImdbCache(Dir);
        await Refresher(http, imdb).RefreshAsync(new[] { Show("tt1"), Show("tt2"), Show("tt3") }, null, CancellationToken.None, "omdb");
        Assert.Equal(2, http.CallsTo("omdbapi"));
        Assert.NotNull(new ImdbCache(Dir).Get("tt1"));
        Assert.Null(new ImdbCache(Dir).Get("tt2"));
    }

    private RatingsRefresher Refresher(FakeHttp http, ImdbCache imdb)
        => new(new RatingCache(Dir), new TmdbClient(http.Client()), new AniListCache(Dir), new AniListClient(http.Client()), new AniListIdMap(Dir, http.Client()), new ListLogger<RatingsRefresher>(), TimeSpan.Zero, imdb, new OmdbClient(http.Client()), TimeSpan.Zero);
}
