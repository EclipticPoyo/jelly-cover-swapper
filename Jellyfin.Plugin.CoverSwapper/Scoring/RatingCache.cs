using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>TMDB average and vote count per title, kept on disk so each title is looked up at most once a month.</summary>
public class RatingCache
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _file;
    private readonly object _lock = new();
    private Dictionary<string, TmdbRating>? _data;

    public RatingCache(string dataFolder) => _file = Path.Combine(dataFolder, "tmdb-ratings.json");

    public static string Key(string kind, string tmdbId) => kind + ":" + tmdbId;

    private Dictionary<string, TmdbRating> Data()
    {
        if (_data is not null)
        {
            return _data;
        }

        try
        {
            _data = File.Exists(_file)
                ? JsonSerializer.Deserialize<Dictionary<string, TmdbRating>>(File.ReadAllText(_file)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            _data = new();
        }

        return _data;
    }

    public TmdbRating? Get(string key)
    {
        lock (_lock)
        {
            return Data().GetValueOrDefault(key);
        }
    }

    public bool IsFresh(string key, DateTime now)
    {
        var r = Get(key);
        return r is not null && now - r.Fetched < MaxAge;
    }

    public void Set(string key, TmdbRating rating)
    {
        lock (_lock)
        {
            Data()[key] = rating;
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Data()));
            File.Move(tmp, _file, overwrite: true);
        }
    }
}
