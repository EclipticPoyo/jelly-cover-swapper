using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>Maps AniDB and MyAnimeList ids to AniList ids, using a trimmed copy of the Fribb anime-lists file kept on disk.</summary>
public class AniListIdMap
{
    public const string SourceUrl = "https://raw.githubusercontent.com/Fribb/anime-lists/master/anime-list-full.json";

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _file;
    private readonly HttpClient _http;
    private readonly object _lock = new();
    private Dictionary<int, int>? _byAniDb;
    private Dictionary<int, int>? _byMal;

    public AniListIdMap(string dataFolder, HttpClient http)
    {
        _file = Path.Combine(dataFolder, "anilist-map.json");
        _http = http;
    }

    public bool IsStale(DateTime now) => !File.Exists(_file) || now - File.GetLastWriteTimeUtc(_file) > MaxAge;

    public int? Resolve(int? anidbId, int? malId)
    {
        lock (_lock)
        {
            Load();
            if (anidbId is { } a && _byAniDb!.TryGetValue(a, out var viaAniDb))
            {
                return viaAniDb;
            }

            if (malId is { } m && _byMal!.TryGetValue(m, out var viaMal))
            {
                return viaMal;
            }

            return null;
        }
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        using var resp = await _http.GetAsync(SourceUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);

        var rows = new List<Row>();
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (Number(e, "anilist_id") is { } list)
            {
                rows.Add(new Row(Number(e, "anidb_id"), Number(e, "mal_id"), list));
            }
        }

        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(rows));
            File.Move(tmp, _file, overwrite: true);
            Index(rows);
        }
    }

    // An id is a number; tolerate an array of numbers by taking the first.
    private static int? Number(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v))
        {
            return null;
        }

        if (v.ValueKind == JsonValueKind.Array)
        {
            v = v.EnumerateArray().FirstOrDefault();
        }

        return v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
    }

    private void Load()
    {
        if (_byAniDb is not null)
        {
            return;
        }

        try
        {
            Index(File.Exists(_file) ? JsonSerializer.Deserialize<List<Row>>(File.ReadAllText(_file)) ?? new() : new());
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            Index(new List<Row>());
        }
    }

    private void Index(List<Row> rows)
    {
        _byAniDb = new Dictionary<int, int>();
        _byMal = new Dictionary<int, int>();
        foreach (var r in rows)
        {
            if (r.AniDb is { } a)
            {
                _byAniDb.TryAdd(a, r.AniList);
            }

            if (r.Mal is { } m)
            {
                _byMal.TryAdd(m, r.AniList);
            }
        }
    }

    public record Row(int? AniDb, int? Mal, int AniList);
}
