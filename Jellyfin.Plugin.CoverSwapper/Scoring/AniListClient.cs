using System.Text;
using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public class AniListClient
{
    public const string Endpoint = "https://graphql.anilist.co";
    public const int BatchSize = 50;

    private const string Query = "query ($ids: [Int]) { Page(perPage: 50) { media(id_in: $ids, type: ANIME) { id averageScore idMal } } }";

    private readonly HttpClient _http;

    public AniListClient(HttpClient http) => _http = http;

    /// <summary>Looks the ids up 50 at a time; ids AniList does not return are absent from the result. Scores are scaled to 0-10.</summary>
    public async Task<IReadOnlyDictionary<int, AniListEntry>> FetchAsync(IReadOnlyList<int> aniListIds, CancellationToken ct)
    {
        var result = new Dictionary<int, AniListEntry>();
        foreach (var batch in aniListIds.Chunk(BatchSize))
        {
            ct.ThrowIfCancellationRequested();
            var payload = JsonSerializer.Serialize(new { query = Query, variables = new { ids = batch } });
            using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
            using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
            if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                throw new HttpRequestException("AniList returned no data");
            }

            foreach (var m in data.GetProperty("Page").GetProperty("media").EnumerateArray())
            {
                double? score = m.TryGetProperty("averageScore", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetDouble() / 10 : null;
                result[m.GetProperty("id").GetInt32()] = new AniListEntry(score, DateTime.UtcNow);
            }
        }

        return result;
    }
}
