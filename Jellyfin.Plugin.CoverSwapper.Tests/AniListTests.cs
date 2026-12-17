using System.Net;
using System.Text.Json;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class AniListTests : TempDirTests
{
    private static int[] IdsIn(string body)
        => JsonDocument.Parse(body).RootElement.GetProperty("variables").GetProperty("ids").EnumerateArray().Select(e => e.GetInt32()).ToArray();

    // Every requested id comes back with score 84, except id 7 which has no score.
    private static (HttpStatusCode, string) Serve(Uri _, string body)
    {
        var media = IdsIn(body).Select(i => "{\"id\":" + i + ",\"averageScore\":" + (i == 7 ? "null" : "84") + ",\"idMal\":1}");
        return (HttpStatusCode.OK, "{\"data\":{\"Page\":{\"media\":[" + string.Join(",", media) + "]}}}");
    }

    [Fact]
    public async Task Fetch_SendsIdIn_AndScalesScoreToTen()
    {
        var h = new FakeHttp { Respond = Serve };
        var r = await new AniListClient(h.Client()).FetchAsync(new[] { 10, 11 }, CancellationToken.None);
        Assert.Contains("id_in", h.Calls[0].Body);
        Assert.Equal(new[] { 10, 11 }, IdsIn(h.Calls[0].Body));
        Assert.Equal(8.4, r[10].Score!.Value, 3);
    }

    [Fact]
    public async Task Fetch_NullScore_IsAnEntryWithNullScore()
    {
        var r = await new AniListClient(new FakeHttp { Respond = Serve }.Client()).FetchAsync(new[] { 7 }, CancellationToken.None);
        Assert.Null(r[7].Score);
    }

    [Fact]
    public async Task Fetch_120Ids_GoOutIn50_50_20()
    {
        var h = new FakeHttp { Respond = Serve };
        var r = await new AniListClient(h.Client()).FetchAsync(Enumerable.Range(1000, 120).ToList(), CancellationToken.None);
        Assert.Equal(new[] { 50, 50, 20 }, h.Calls.Select(c => IdsIn(c.Body).Length));
        Assert.Equal(120, r.Count);
    }

    [Fact]
    public async Task Fetch_IdsAniListDoesNotReturn_AreAbsent()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """{"data":{"Page":{"media":[]}}}""") };
        Assert.Empty(await new AniListClient(h.Client()).FetchAsync(new[] { 5 }, CancellationToken.None));
    }

    [Fact]
    public async Task Fetch_ServerError_Throws()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.InternalServerError, "") };
        await Assert.ThrowsAsync<HttpRequestException>(() => new AniListClient(h.Client()).FetchAsync(new[] { 5 }, CancellationToken.None));
    }

    [Fact]
    public void Cache_RoundTripsAndTracksFreshness()
    {
        var c = new AniListCache(Dir);
        Assert.False(c.IsFresh(10, DateTime.UtcNow));
        c.Set(10, new AniListEntry(8.4, DateTime.UtcNow.AddDays(-31)));
        Assert.False(c.IsFresh(10, DateTime.UtcNow));
        c.Set(10, new AniListEntry(8.4, DateTime.UtcNow));
        c.Set(11, new AniListEntry(null, DateTime.UtcNow));
        c.Save();
        var again = new AniListCache(Dir);
        Assert.True(again.IsFresh(10, DateTime.UtcNow));
        Assert.Equal(8.4, again.Get(10)!.Score!.Value, 3);
        Assert.True(again.IsFresh(11, DateTime.UtcNow));
        Assert.Null(again.Get(11)!.Score);
    }

    [Fact]
    public void Cache_CorruptFile_LoadsEmpty()
    {
        File.WriteAllText(Path.Combine(Dir, "anilist-scores.json"), "garbage");
        Assert.Null(new AniListCache(Dir).Get(1));
    }
}
