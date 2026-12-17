using Jellyfin.Plugin.CoverSwapper.Fonts;
using Xunit;

namespace Jellyfin.Plugin.CoverSwapper.Tests;

public class FontCatalogTests
{
    // Copied from FH.FONTS in Figurehead src/model.js.
    public static IEnumerable<object[]> Families() => new (string, int)[]
    {
        ("Anton", 400), ("Bebas Neue", 400), ("Oswald", 600), ("League Gothic", 400), ("Archivo Black", 400),
        ("Montserrat", 800), ("Poppins", 700), ("Russo One", 400), ("Inter", 600),
        ("Playfair Display", 800), ("Cinzel", 700), ("DM Serif Display", 400), ("Abril Fatface", 400),
        ("Cormorant Garamond", 700), ("Yeseva One", 400), ("Cinzel Decorative", 700), ("Fraunces", 800),
        ("Syne", 800), ("Unbounded", 700), ("Italiana", 400), ("Poiret One", 400),
        ("Big Shoulders Display", 800), ("Major Mono Display", 400),
        ("Monoton", 400), ("Limelight", 400), ("Bungee", 400), ("Righteous", 400), ("Orbitron", 800),
        ("Pirata One", 400), ("Rye", 400), ("Creepster", 400), ("Permanent Marker", 400),
    }.Select(f => new object[] { f.Item1, f.Item2 });

    [Theory]
    [MemberData(nameof(Families))]
    public void EveryFigureheadFamily_Resolves(string family, int weight)
    {
        Assert.True(FontCatalog.Exists(family, weight));
        using var tf = FontCatalog.TryGet(family, weight);
        Assert.NotNull(tf);
        Assert.True(tf!.GlyphCount > 20);
    }

    [Fact]
    public void Unknown_ReturnsNull()
    {
        Assert.False(FontCatalog.Exists("Comic Nope", 400));
        Assert.Null(FontCatalog.TryGet("Comic Nope", 400));
    }

    [Fact]
    public void Fallback_DoesNotThrow_ForJapanese()
    {
        using var tf = FontCatalog.Fallback("アニメ");
        Assert.NotNull(tf);
    }
}
