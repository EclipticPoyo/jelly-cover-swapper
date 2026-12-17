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
}

public class PluginConfiguration : BasePluginConfiguration
{
    public int IntervalMinutes { get; set; } = 30;

    // Draw the library name on every artwork-mode cover using the uploaded template (on by default).
    public bool ApplyTemplateToAll { get; set; } = true;

    // Artwork mode, all libraries: skip titles whose community rating is below this (null = no minimum).
    public double? MinRating { get; set; }

    // With a minimum set, also skip titles that have no community rating.
    public bool SkipUnrated { get; set; }

    // Artwork mode, all libraries: skip titles whose critic rating (0-100, needs OMDb-style metadata) is below this.
    public double? MinCriticRating { get; set; }

    // Artwork mode, all libraries: only use the N highest community-rated titles of each library (null = all).
    public int? TopRatedCount { get; set; }

    public List<LibrarySetting> Libraries { get; set; } = new();
}
