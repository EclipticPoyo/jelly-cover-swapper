using Jellyfin.Plugin.CoverSwapper.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

public class FolderSource : ICoverSource
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp" };

    private readonly ILogger<FolderSource> _logger;

    public FolderSource(ILogger<FolderSource> logger) => _logger = logger;

    public IReadOnlyList<string> GetCandidates(LibrarySetting library)
    {
        if (string.IsNullOrWhiteSpace(library.FolderPath))
        {
            return Array.Empty<string>();
        }

        try
        {
            return Directory.EnumerateFiles(library.FolderPath)
                .Where(f => Extensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Cannot read cover folder {Path}", library.FolderPath);
            return Array.Empty<string>();
        }
    }
}
