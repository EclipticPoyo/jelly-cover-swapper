using Jellyfin.Plugin.CoverSwapper.Sources;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class ProviderIdsTests
{
    private static Func<string, string?> Has(params (string Key, string? Value)[] ids)
        => key => ids.FirstOrDefault(i => i.Key == key).Value;

    [Fact]
    public void First_TakesTheFirstNonBlankKey()
        => Assert.Equal("5", ProviderIds.First(Has(("Tmdb", " "), ("TheMovieDb", "5")), "Tmdb", "TheMovieDb"));

    [Fact]
    public void First_NoneFound_IsNull()
        => Assert.Null(ProviderIds.First(Has(), "Tmdb", "TheMovieDb"));

    [Fact]
    public void FirstInt_ParsesOrIsNull()
    {
        Assert.Equal(16282, ProviderIds.FirstInt(Has(("AniDB", "16282")), "AniDB"));
        Assert.Null(ProviderIds.FirstInt(Has(("AniDB", "abc")), "AniDB"));
        Assert.Null(ProviderIds.FirstInt(Has(), "AniDB"));
    }
}
