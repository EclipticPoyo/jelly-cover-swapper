using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.CoverSwapper.Configuration;

public enum SourceKind
{
    ContentArtwork = 0,
    Folder = 1,
}

public class LibrarySetting
{
    public Guid LibraryId { get; set; }

    public bool Enabled { get; set; }

    public SourceKind Source { get; set; } = SourceKind.ContentArtwork;

    public string? FolderPath { get; set; }

    public bool Random { get; set; }

    public int NextIndex { get; set; }

    public string? BackupImagePath { get; set; }

    public string? LastImagePath { get; set; }

    // Which image types artwork mode pulls from the library's items.
    public bool UseBackdrops { get; set; } = true;

    public bool UsePosters { get; set; }

    public bool UseThumbs { get; set; }

    public bool UseBanners { get; set; }

    // Artwork mode never uses the titles listed here.
    public List<Guid> BlacklistedItemIds { get; set; } = new();

    // Settings saved before the rename kept this list as ExcludedItemIds; it is read into the blacklist and never written back.
    [System.Text.Json.Serialization.JsonIgnore]
    public System.Collections.ObjectModel.Collection<Guid> ExcludedItemIds => new ToBlacklist(BlacklistedItemIds);

    private sealed class ToBlacklist : System.Collections.ObjectModel.Collection<Guid>
    {
        private readonly List<Guid> _target;

        public ToBlacklist(List<Guid> target) => _target = target;

        protected override void InsertItem(int index, Guid item)
        {
            if (!_target.Contains(item))
            {
                _target.Add(item);
            }
        }
    }

    public bool ShouldSerializeExcludedItemIds() => false;

    // Artwork mode always uses the titles listed here (when they have usable art), whatever their score or the top-percent cutoff.
    public List<Guid> WhitelistedItemIds { get; set; } = new();

    // Artwork mode draws only from the best this-percent of titles by score (0 = every title).
    public int BestPercent { get; set; } = 25;

    // Artwork mode only uses titles scoring at least this (0-10, null = no minimum).
    public double? MinScore { get; set; }

    /// <summary>A copy with BestPercent and MinScore replaced (clamped) for previewing unsaved input; null keeps the saved value.</summary>
    public LibrarySetting WithPreview(int? bestPercent, double? minScore)
    {
        var copy = (LibrarySetting)MemberwiseClone();
        copy.BlacklistedItemIds = new List<Guid>(BlacklistedItemIds);
        copy.WhitelistedItemIds = new List<Guid>(WhitelistedItemIds);
        copy.BestPercent = bestPercent is { } v ? Math.Clamp(v, 0, 100) : BestPercent;
        copy.MinScore = minScore is { } m ? Math.Clamp(m, 0, 10) : MinScore;
        return copy;
    }
}

public class PluginConfiguration : BasePluginConfiguration
{
    public int IntervalMinutes { get; set; } = 30;

    // Draw the library name on every artwork-mode cover using the uploaded template (on by default).
    public bool ApplyTemplateToAll { get; set; } = true;


    // Optional TMDB API key (v3 key or v4 read token) for scoring movies and shows.
    public string? TmdbApiKey { get; set; }

    // Optional OMDb API key; gives movies and shows their IMDb rating, which is preferred over TMDB.
    public string? OmdbApiKey { get; set; }

    public List<LibrarySetting> Libraries { get; set; } = new();
}
