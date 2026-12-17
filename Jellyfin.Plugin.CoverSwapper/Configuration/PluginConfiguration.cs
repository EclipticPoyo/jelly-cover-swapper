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

    public List<Guid> ExcludedItemIds { get; set; } = new();

    // Artwork mode draws only from the best this-percent of titles by score (0 = every title).
    public int BestPercent { get; set; } = 25;

    /// <summary>A copy with BestPercent replaced (clamped to 0-100) for previewing unsaved input; null keeps the saved value.</summary>
    public LibrarySetting WithBestPercent(int? percent)
    {
        var copy = (LibrarySetting)MemberwiseClone();
        copy.ExcludedItemIds = new List<Guid>(ExcludedItemIds);
        copy.BestPercent = percent is { } v ? Math.Clamp(v, 0, 100) : BestPercent;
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

    public List<LibrarySetting> Libraries { get; set; } = new();
}
