using System.Collections.Concurrent;
using System.Reflection;
using SkiaSharp;

namespace Jellyfin.Plugin.CoverSwapper.Fonts;

/// <summary>The fonts Figurehead offers, bundled as embedded resources. Callers dispose what they get.</summary>
public static class FontCatalog
{
    // Family name -> embedded file. Variable families were bundled as the one static weight Figurehead uses.
    private static readonly Dictionary<string, string> Families = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Anton"] = "Anton", ["Bebas Neue"] = "BebasNeue", ["Oswald"] = "Oswald",
        ["League Gothic"] = "LeagueGothic", ["Archivo Black"] = "ArchivoBlack",
        ["Montserrat"] = "Montserrat", ["Poppins"] = "Poppins", ["Russo One"] = "RussoOne",
        ["Inter"] = "Inter", ["Playfair Display"] = "PlayfairDisplay", ["Cinzel"] = "Cinzel",
        ["DM Serif Display"] = "DMSerifDisplay", ["Abril Fatface"] = "AbrilFatface",
        ["Cormorant Garamond"] = "CormorantGaramond", ["Yeseva One"] = "YesevaOne",
        ["Cinzel Decorative"] = "CinzelDecorative", ["Fraunces"] = "Fraunces",
        ["Syne"] = "Syne", ["Unbounded"] = "Unbounded", ["Italiana"] = "Italiana",
        ["Poiret One"] = "PoiretOne", ["Big Shoulders Display"] = "BigShouldersDisplay",
        ["Major Mono Display"] = "MajorMonoDisplay", ["Monoton"] = "Monoton",
        ["Limelight"] = "Limelight", ["Bungee"] = "Bungee", ["Righteous"] = "Righteous",
        ["Orbitron"] = "Orbitron", ["Pirata One"] = "PirataOne", ["Rye"] = "Rye",
        ["Creepster"] = "Creepster", ["Permanent Marker"] = "PermanentMarker",
    };

    private static readonly ConcurrentDictionary<string, SKData> Data = new();

    public static bool Exists(string family, int weight) => Families.ContainsKey(family);

    public static SKTypeface? TryGet(string family, int weight) =>
        Families.TryGetValue(family, out var file) ? SKTypeface.FromData(Data.GetOrAdd(file, Load)) : null;

    /// <summary>A typeface that has the glyphs for the first character the title font cannot draw; the default face when none is found.</summary>
    public static SKTypeface Fallback(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            var tf = SKFontManager.Default.MatchCharacter(rune.Value);
            if (tf is not null)
            {
                return tf;
            }
        }

        return SKTypeface.Default;
    }

    private static SKData Load(string file)
    {
        var name = $"Jellyfin.Plugin.CoverSwapper.Fonts.{file}.ttf";
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing font resource {name}");
        return SKData.Create(s);
    }
}
