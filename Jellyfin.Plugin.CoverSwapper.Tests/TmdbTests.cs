using System.Net;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class TmdbTests : TempDirTests
{
    private static TmdbRating T(double avg, int votes, DateTime fetched) => new(avg, votes, fetched);

    [Fact]
    public void Cache_RoundTripsAndTracksFreshness()
    {
        var c = new RatingCache(Dir);
        var key = RatingCache.Key("movie", "603");
        Assert.False(c.IsFresh(key, DateTime.UtcNow));
        c.Set(key, T(8.2, 25000, DateTime.UtcNow.AddDays(-31)));
        Assert.False(c.IsFresh(key, DateTime.UtcNow));
        c.Set(key, T(8.2, 25000, DateTime.UtcNow));
        c.Save();
        var again = new RatingCache(Dir);
        Assert.True(again.IsFresh(key, DateTime.UtcNow));
        Assert.Equal(25000, again.Get(key)!.Votes);
    }

    [Fact]
    public void Cache_CorruptFile_LoadsEmpty()
    {
        File.WriteAllText(Path.Combine(Dir, "tmdb-ratings.json"), "{not json");
        Assert.Null(new RatingCache(Dir).Get("movie:1"));
    }

    [Fact]
    public async Task Client_ParsesRating_UsesQueryKeyForV3_AndHeaderForToken()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """{"vote_average": 8.4, "vote_count": 1234}""") };
        var client = new TmdbClient(h.Client());
        var r = await client.FetchAsync("tv", "1399", "abc123", CancellationToken.None);
        Assert.Equal((8.4, 1234), (r!.Average, r.Votes));
        Assert.Contains("/3/tv/1399?api_key=abc123", h.Calls[0].Uri.ToString());
        Assert.Null(h.Calls[0].Request.Headers.Authorization);

        await client.FetchAsync("movie", "603", "eyJhbGciOi.token", CancellationToken.None);
        Assert.DoesNotContain("api_key", h.Calls[1].Uri.ToString());
        Assert.Equal("Bearer", h.Calls[1].Request.Headers.Authorization!.Scheme);
    }

    [Fact]
    public async Task Client_NotFoundIsNull_BadKeyThrows()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.NotFound, "{}") };
        var client = new TmdbClient(h.Client());
        Assert.Null(await client.FetchAsync("movie", "1", "k", CancellationToken.None));
        h.Respond = (_, _) => (HttpStatusCode.Unauthorized, "{}");
        await Assert.ThrowsAsync<TmdbAuthException>(() => client.FetchAsync("movie", "1", "k", CancellationToken.None));
    }
}
