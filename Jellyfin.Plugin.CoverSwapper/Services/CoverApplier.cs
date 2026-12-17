using Jellyfin.Plugin.CoverSwapper.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Services;

public interface ICoverApplier
{
    Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct);

    Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct);

    Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct);
}

public class CoverApplier : ICoverApplier
{
    private readonly ILibraryManager _libraryManager;
    private readonly IProviderManager _providerManager;
    private readonly ILogger<CoverApplier> _logger;

    public CoverApplier(ILibraryManager libraryManager, IProviderManager providerManager, ILogger<CoverApplier> logger)
    {
        _libraryManager = libraryManager;
        _providerManager = providerManager;
        _logger = logger;
    }

    private static string BackupDir => Path.Combine(Plugin.Instance!.DataFolderPath, "backups");

    public async Task BackupIfNeededAsync(LibrarySetting library, CancellationToken ct)
    {
        if (library.BackupImagePath is not null)
        {
            return;
        }

        var item = _libraryManager.GetItemById(library.LibraryId);
        var current = item?.GetImages(ImageType.Primary).FirstOrDefault();
        if (current is null || !File.Exists(current.Path))
        {
            return;
        }

        Directory.CreateDirectory(BackupDir);
        var dest = Path.Combine(BackupDir, library.LibraryId.ToString("N") + Path.GetExtension(current.Path));
        if (File.Exists(dest))
        {
            // Never overwrite an existing backup: it is the real original.
            library.BackupImagePath = dest;
            return;
        }

        await using var src = File.OpenRead(current.Path);
        await using var dst = File.Create(dest);
        await src.CopyToAsync(dst, ct).ConfigureAwait(false);
        library.BackupImagePath = dest;
    }

    public async Task<bool> ApplyAsync(Guid libraryId, string imagePath, CancellationToken ct)
    {
        var item = _libraryManager.GetItemById(libraryId);
        if (item is null || !File.Exists(imagePath))
        {
            return false;
        }

        try
        {
            await using var stream = File.OpenRead(imagePath);
            await _providerManager.SaveImage(item, stream, MimeFor(imagePath), ImageType.Primary, null, ct).ConfigureAwait(false);
            await item.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate, ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not apply {Image} to library {Library}", imagePath, libraryId);
            return false;
        }
    }

    public async Task<bool> RestoreAsync(LibrarySetting library, CancellationToken ct)
    {
        if (library.BackupImagePath is null)
        {
            return false;
        }

        var ok = await ApplyAsync(library.LibraryId, library.BackupImagePath, ct).ConfigureAwait(false);
        if (ok)
        {
            library.BackupImagePath = null;
        }

        return ok;
    }

    private static string MimeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => "image/jpeg",
    };
}
