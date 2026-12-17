using System.Text.Json;

namespace Jellyfin.Plugin.CoverSwapper.Scoring;

/// <summary>AniList's score (0-10, null when it has none) per AniList id, kept on disk so each title is asked about at most once a month.</summary>
public record AniListEntry(double? Score, DateTime Fetched);

public class AniListCache
{
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    private readonly string _file;
    private readonly object _lock = new();
    private Dictionary<int, AniListEntry>? _data;

    public AniListCache(string dataFolder) => _file = Path.Combine(dataFolder, "anilist-scores.json");

    private Dictionary<int, AniListEntry> Data()
    {
        if (_data is not null)
        {
            return _data;
        }

        try
        {
            _data = File.Exists(_file)
                ? JsonSerializer.Deserialize<Dictionary<int, AniListEntry>>(File.ReadAllText(_file)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            _data = new();
        }

        return _data;
    }

    public AniListEntry? Get(int id)
    {
        lock (_lock)
        {
            return Data().GetValueOrDefault(id);
        }
    }

    public bool IsFresh(int id, DateTime now)
    {
        var e = Get(id);
        return e is not null && now - e.Fetched < MaxAge;
    }

    public void Set(int id, AniListEntry entry)
    {
        lock (_lock)
        {
            Data()[id] = entry;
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
