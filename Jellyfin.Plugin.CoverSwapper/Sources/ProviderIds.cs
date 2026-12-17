namespace Jellyfin.Plugin.CoverSwapper.Sources;

/// <summary>Reads a provider id that different plugins store under different key names.</summary>
public static class ProviderIds
{
    public static string? First(Func<string, string?> get, params string[] keys)
        => keys.Select(get).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    public static int? FirstInt(Func<string, string?> get, params string[] keys)
        => int.TryParse(First(get, keys), out var n) ? n : null;
}
