using System.Net;
using Jellyfin.Plugin.CoverSwapper.Scoring;
using Jellyfin.Plugin.CoverSwapper.Tests.Support;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class AniListIdMapTests : TempDirTests
{
    private const string Served = """[{"anidb_id":1,"anilist_id":10,"mal_id":100},{"anidb_id":2,"mal_id":200},{"mal_id":300,"anilist_id":30},{"anidb_id":4,"anilist_id":40,"mal_id":300}]""";

    private static FakeHttp Ok() => new() { Respond = (_, _) => (HttpStatusCode.OK, Served) };

    private async Task<AniListIdMap> Loaded()
    {
        var map = new AniListIdMap(Dir, Ok().Client());
        await map.RefreshAsync(CancellationToken.None);
        return map;
    }

    [Fact]
    public async Task Resolve_UsesAniDbThenMal()
    {
        var map = await Loaded();
        Assert.Equal(10, map.Resolve(1, null));
        Assert.Null(map.Resolve(2, null));
        Assert.Null(map.Resolve(null, 200));
        Assert.Equal(30, map.Resolve(null, 300));
        Assert.Null(map.Resolve(999, null));
        Assert.Equal(10, map.Resolve(1, 300));
    }

    [Fact]
    public void Resolve_BeforeAnyDownload_IsNull()
        => Assert.Null(new AniListIdMap(Dir, Ok().Client()).Resolve(1, null));

    [Fact]
    public async Task IsStale_MissingThenFreshThenOld()
    {
        var map = new AniListIdMap(Dir, Ok().Client());
        Assert.True(map.IsStale(DateTime.UtcNow));
        await map.RefreshAsync(CancellationToken.None);
        Assert.False(map.IsStale(DateTime.UtcNow));
        File.SetLastWriteTimeUtc(Path.Combine(Dir, "anilist-map.json"), DateTime.UtcNow.AddDays(-31));
        Assert.True(map.IsStale(DateTime.UtcNow));
    }

    [Fact]
    public async Task FailedRefresh_KeepsThePreviousMap()
    {
        await Loaded();
        var failing = new AniListIdMap(Dir, new FakeHttp { Respond = (_, _) => (HttpStatusCode.InternalServerError, "") }.Client());
        await Assert.ThrowsAsync<HttpRequestException>(() => failing.RefreshAsync(CancellationToken.None));
        Assert.Equal(10, failing.Resolve(1, null));
    }

    [Fact]
    public async Task NewInstance_ReadsTheSavedFile()
    {
        await Loaded();
        Assert.Equal(10, new AniListIdMap(Dir, Ok().Client()).Resolve(1, null));
    }

    [Fact]
    public async Task ArrayValuedIds_AreTolerated()
    {
        var h = new FakeHttp { Respond = (_, _) => (HttpStatusCode.OK, """[{"anidb_id":5,"anilist_id":[50,51],"mal_id":[500]}]""") };
        var map = new AniListIdMap(Dir, h.Client());
        await map.RefreshAsync(CancellationToken.None);
        Assert.Equal(50, map.Resolve(5, null));
    }
}
