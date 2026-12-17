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

    // Draw the library name on the cover using the uploaded template (artwork mode only).
    public bool UseTemplate { get; set; }

    // Artwork mode skips titles rated below this (null = no minimum), and any title listed in ExcludedItemIds.
    public double? MinRating { get; set; }

    // With a minimum set, also skip titles that have no rating.
    public bool SkipUnrated { get; set; }

    public List<Guid> ExcludedItemIds { get; set; } = new();
}

public class PluginConfiguration : BasePluginConfiguration
{
    public int IntervalMinutes { get; set; } = 30;

    // Draw the template on every artwork-mode library; when off, each library's own UseTemplate decides.
    public bool ApplyTemplateToAll { get; set; }

    // Artwork mode, all libraries: skip titles whose community rating is below this (null = no minimum).
    public double? MinRating { get; set; }

    // With a minimum set, also skip titles that have no community rating.
    public bool SkipUnrated { get; set; }

    public List<LibrarySetting> Libraries { get; set; } = new();
}
