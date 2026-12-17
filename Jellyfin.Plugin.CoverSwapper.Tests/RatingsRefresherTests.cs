using System.Net;
using System.Text.Json;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class RatingsRefresherTests : TempDirTests
{
    private const string MapJson = """[{"anidb_id":1,"anilist_id":10,"mal_id":100}]""";

    private readonly RatingCache _tmdb;
    private readonly AniListCache _aniList;
    private readonly FakeHttp _http = new();
    private readonly ListLogger<RatingsRefresher> _log = new();
    private readonly AniListIdMap _map;
    private readonly RatingsRefresher _refresher;

    public RatingsRefresherTests()
    {
        _tmdb = new RatingCache(Dir);
        _aniList = new AniListCache(Dir);
        _map = new AniListIdMap(Dir, _http.Client());
        _http.Respond = Route;
        _refresher = new RatingsRefresher(_tmdb, new TmdbClient(_http.Client()), _aniList, new AniListClient(_http.Client()), _map, _log, TimeSpan.Zero);
    }

    public Func<Uri, string, (HttpStatusCode, string)> TmdbResponse { get; set; } = (_, _) => (HttpStatusCode.OK, """{"vote_average": 7.5, "vote_count": 900}""");

    public Func<Uri, string, (HttpStatusCode, string)>? AniListResponse { get; set; }

    public Func<Uri, string, (HttpStatusCode, string)> MapResponse { get; set; } = (_, _) => (HttpStatusCode.OK, MapJson);

    private (HttpStatusCode, string) Route(Uri uri, string body)
    {
        if (uri.Host.Contains("themoviedb", StringComparison.Ordinal))
        {
            return TmdbResponse(uri, body);
        }

        if (uri.Host.Contains("anilist", StringComparison.Ordinal))
        {
            return (AniListResponse ?? DefaultAniList)(uri, body);
        }

        return MapResponse(uri, body);
    }

    private static (HttpStatusCode, string) DefaultAniList(Uri _, string body)
    {
        var ids = JsonDocument.Parse(body).RootElement.GetProperty("variables").GetProperty("ids").EnumerateArray().Select(e => e.GetInt32());
        var media = ids.Select(i => "{\"id\":" + i + ",\"averageScore\":84,\"idMal\":1}");
        return (HttpStatusCode.OK, "{\"data\":{\"Page\":{\"media\":[" + string.Join(",", media) + "]}}}");
    }

    private static TitleInfo Movie(string tmdb) => new(Guid.NewGuid(), "m" + tmdb, TitleKind.Movie, null, null, null, tmdb, null, false, new Dictionary<ImageType, IReadOnlyList<string>>());

    private static TitleInfo Anime(int? aniList = null, int? aniDb = null, int? mal = null) => new(Guid.NewGuid(), "a", TitleKind.Series, aniList, aniDb, mal, null, null, false, new Dictionary<ImageType, IReadOnlyList<string>>());

    [Fact]
    public void TitleInfo_TmdbKey_AndAniListResolution()
    {
        Assert.Equal("movie:603", Movie("603").TmdbKey);
        Assert.Equal("tv:1", (Movie("1") with { Kind = TitleKind.Series }).TmdbKey);
        Assert.Null((Movie("1") with { Kind = TitleKind.Other }).TmdbKey);
        Assert.Null((Movie("1") with { TmdbId = null }).TmdbKey);
        Assert.Equal(7, Anime(aniList: 7, aniDb: 1).ResolveAniListId(_map));
        Assert.Null(Anime(aniDb: 1).ResolveAniListId(_map));
    }

    [Fact]
    public async Task StaleTmdb_IsFetchedAndCached_FreshIsNot()
    {
        _tmdb.Set("movie:604", new TmdbRating(6, 10, DateTime.UtcNow));
        await _refresher.RefreshAsync(new[] { Movie("603"), Movie("604") }, "key", CancellationToken.None);
        Assert.Equal(1, _http.CallsTo("themoviedb"));
        Assert.Equal(900, _tmdb.Get("movie:603")!.Votes);
        Assert.Equal(10, _tmdb.Get("movie:604")!.Votes);
        Assert.Equal(900, new RatingCache(Dir).Get("movie:603")!.Votes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task BlankKey_MakesNoTmdbCall(string? key)
    {
        await _refresher.RefreshAsync(new[] { Movie("603") }, key, CancellationToken.None);
        Assert.Equal(0, _http.CallsTo("themoviedb"));
    }

    [Fact]
    public async Task BadKey_StopsTmdb_LogsOnce_AniListStillRuns()
    {
        TmdbResponse = (_, _) => (HttpStatusCode.Unauthorized, "{}");
        await _refresher.RefreshAsync(new[] { Movie("1"), Movie("2"), Anime(aniList: 10) }, "bad", CancellationToken.None);
        Assert.Equal(1, _http.CallsTo("themoviedb"));
        Assert.Equal(1, _log.Warnings);
        Assert.Equal(8.4, _aniList.Get(10)!.Score!.Value, 3);
    }

    [Fact]
    public async Task OneTmdbFailure_DoesNotStopTheRest_AndIsNotCached()
    {
        TmdbResponse = (uri, _) => uri.AbsolutePath.EndsWith("/2", StringComparison.Ordinal) ? (HttpStatusCode.InternalServerError, "") : (HttpStatusCode.OK, """{"vote_average": 7, "vote_count": 50}""");
        await _refresher.RefreshAsync(new[] { Movie("1"), Movie("2"), Movie("3") }, "key", CancellationToken.None);
        Assert.NotNull(_tmdb.Get("movie:1"));
        Assert.Null(_tmdb.Get("movie:2"));
        Assert.NotNull(_tmdb.Get("movie:3"));
    }

    [Fact]
    public async Task TmdbNotFound_IsCachedWithNoVotes()
    {
        TmdbResponse = (_, _) => (HttpStatusCode.NotFound, "{}");
        await _refresher.RefreshAsync(new[] { Movie("9") }, "key", CancellationToken.None);
        Assert.Equal(0, _tmdb.Get("movie:9")!.Votes);
        Assert.True(_tmdb.IsFresh("movie:9", DateTime.UtcNow));
    }

    [Fact]
    public async Task AnimeWithOnlyAniDbId_RefreshesMap_ThenFetchesOneBatch()
    {
        await _refresher.RefreshAsync(new[] { Anime(aniDb: 1) }, null, CancellationToken.None);
        Assert.Equal(1, _http.CallsTo("githubusercontent"));
        Assert.Equal(1, _http.CallsTo("anilist"));
        Assert.Equal(8.4, _aniList.Get(10)!.Score!.Value, 3);
    }

    [Fact]
    public async Task NoAnimeIds_NeverDownloadsTheMap()
    {
        await _refresher.RefreshAsync(new[] { Movie("1") }, "key", CancellationToken.None);
        Assert.Equal(0, _http.CallsTo("githubusercontent"));
        Assert.Equal(0, _http.CallsTo("anilist"));
    }

    [Fact]
    public async Task AniListOutage_LeavesCacheIntact_AndCompletes()
    {
        _aniList.Set(10, new AniListEntry(7.0, DateTime.UtcNow.AddDays(-40)));
        AniListResponse = (_, _) => throw new HttpRequestException("down");
        await _refresher.RefreshAsync(new[] { Anime(aniList: 10) }, null, CancellationToken.None);
        Assert.Equal(7.0, _aniList.Get(10)!.Score!.Value, 3);
        Assert.True(_log.Warnings >= 1);
    }

    [Fact]
    public async Task MapDownloadFailure_IsLogged_AndTheRestStillRuns()
    {
        MapResponse = (_, _) => (HttpStatusCode.InternalServerError, "");
        await _refresher.RefreshAsync(new[] { Anime(aniDb: 1), Movie("603") }, "key", CancellationToken.None);
        Assert.True(_log.Warnings >= 1);
        Assert.NotNull(_tmdb.Get("movie:603"));
    }

    [Fact]
    public async Task MoreThanTheCapStale_AreBoundedPerRun()
    {
        var movies = Enumerable.Range(1, RatingsRefresher.MaxLookupsPerRun + 50).Select(i => Movie(i.ToString())).ToList();
        var anime = Enumerable.Range(100000, RatingsRefresher.MaxLookupsPerRun + 50).Select(i => Anime(aniList: i)).ToList();
        await _refresher.RefreshAsync(movies.Concat(anime).ToList(), "key", CancellationToken.None);
        Assert.Equal(RatingsRefresher.MaxLookupsPerRun, _http.CallsTo("themoviedb"));
        var requested = _http.Calls.Where(c => c.Uri.Host.Contains("anilist")).Sum(c => JsonDocument.Parse(c.Body).RootElement.GetProperty("variables").GetProperty("ids").GetArrayLength());
        Assert.Equal(RatingsRefresher.MaxLookupsPerRun, requested);
    }

    [Fact]
    public async Task Cancellation_Propagates()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _refresher.RefreshAsync(new[] { Movie("1") }, "key", cts.Token));
    }
}
