using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public class TmdbAuthException : Exception
{
    public TmdbAuthException() : base("TMDB rejected the API key") { }
}

public class TmdbClient
{
    private readonly HttpClient _http;

    public TmdbClient(HttpClient http) => _http = http;

    /// <summary>kind is "movie" or "tv". Returns null when TMDB does not know the id. Throws TmdbAuthException for a bad key.</summary>
    public async Task<TmdbRating?> FetchAsync(string kind, string tmdbId, string apiKey, CancellationToken ct)
    {
        var url = $"https://api.themoviedb.org/3/{kind}/{Uri.EscapeDataString(tmdbId)}";
        // A v4 read token is a long JWT and goes in a header; a v3 key goes in the query string.
        var bearer = apiKey.StartsWith("eyJ", StringComparison.Ordinal);
        if (!bearer)
        {
            url += "?api_key=" + Uri.EscapeDataString(apiKey);
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (bearer)
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        }

        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if (resp.StatusCode is HttpStatusCode.Unauthorized)
        {
            throw new TmdbAuthException();
        }

        if (resp.StatusCode is HttpStatusCode.NotFound)
        {
            return null;
        }

        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        var root = doc.RootElement;
        if (!root.TryGetProperty("vote_average", out var avg) || !root.TryGetProperty("vote_count", out var votes))
        {
            return null;
        }

        return new TmdbRating(avg.GetDouble(), votes.GetInt32(), DateTime.UtcNow);
    }
}
