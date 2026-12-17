using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

public record ImdbRating(double Rating, int Votes, DateTime Fetched);

/// <summary>IMDb rating and vote count per title id, kept on disk so each title is looked up at most once a month.</summary>
public class ImdbCache
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _file;
    private readonly object _lock = new();
    private Dictionary<string, ImdbRating>? _data;

    public ImdbCache(string dataFolder) => _file = Path.Combine(dataFolder, "imdb-ratings.json");

    private Dictionary<string, ImdbRating> Data()
    {
        if (_data is not null)
        {
            return _data;
        }

        try
        {
            _data = File.Exists(_file)
                ? JsonSerializer.Deserialize<Dictionary<string, ImdbRating>>(File.ReadAllText(_file)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            _data = new();
        }

        return _data;
    }

    public ImdbRating? Get(string imdbId)
    {
        lock (_lock)
        {
            return Data().GetValueOrDefault(imdbId);
        }
    }

    public bool IsFresh(string imdbId, DateTime now)
    {
        var r = Get(imdbId);
        return r is not null && now - r.Fetched < MaxAge;
    }

    public void Set(string imdbId, ImdbRating rating)
    {
        lock (_lock)
        {
            Data()[imdbId] = rating;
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
