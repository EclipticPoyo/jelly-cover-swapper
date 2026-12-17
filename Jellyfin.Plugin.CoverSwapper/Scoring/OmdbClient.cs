using System.Globalization;
using System.Net;
using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public class OmdbAuthException : Exception
{
    public OmdbAuthException() : base("OMDb rejected the API key") { }
}

public class OmdbLimitException : Exception
{
    public OmdbLimitException() : base("OMDb daily request limit reached") { }
}

/// <summary>Reads a title's IMDb rating and vote count from the OMDb API.</summary>
public class OmdbClient
{
    private readonly HttpClient _http;

    public OmdbClient(HttpClient http) => _http = http;

    /// <summary>Returns null when OMDb has no rating for the id. Throws OmdbAuthException for a bad key and OmdbLimitException when the day's quota is used up.</summary>
    public async Task<ImdbRating?> FetchAsync(string imdbId, string apiKey, CancellationToken ct)
    {
        var url = $"https://www.omdbapi.com/?i={Uri.EscapeDataString(imdbId)}&apikey={Uri.EscapeDataString(apiKey)}";
        using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(text);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            resp.EnsureSuccessStatusCode();
            return null;
        }

        var error = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("Error", out var e) ? e.GetString() ?? string.Empty : string.Empty;
        if (error.Contains("limit", StringComparison.OrdinalIgnoreCase))
        {
            throw new OmdbLimitException();
        }

        if (resp.StatusCode is HttpStatusCode.Unauthorized || error.Contains("API key", StringComparison.OrdinalIgnoreCase))
        {
            throw new OmdbAuthException();
        }

        if (error.Length > 0)
        {
            return null;
        }

        resp.EnsureSuccessStatusCode();
        var rating = Str(root, "imdbRating");
        var votes = Str(root, "imdbVotes").Replace(",", string.Empty, StringComparison.Ordinal);
        if (!double.TryParse(rating, NumberStyles.Float, CultureInfo.InvariantCulture, out var r)
            || !int.TryParse(votes, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            return null;
        }

        return new ImdbRating(r, v, DateTime.UtcNow);
    }

    private static string Str(JsonElement root, string name)
        => root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? string.Empty : string.Empty;
}
