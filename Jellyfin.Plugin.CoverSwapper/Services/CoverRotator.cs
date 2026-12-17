using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Selection;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Services;

public class CoverRotator
{
    private readonly ICoverApplier _applier;
    private readonly Func<SourceKind, ICoverSource> _sources;
    private readonly ILogger<CoverRotator> _logger;
    private readonly Random _rng;

    public CoverRotator(ICoverApplier applier, Func<SourceKind, ICoverSource> sources, ILogger<CoverRotator> logger, Random rng)
    {
        _applier = applier;
        _sources = sources;
        _logger = logger;
        _rng = rng;
    }

    public async Task<int> RestoreAllAsync(PluginConfiguration cfg, CancellationToken ct)
    {
        var restored = 0;
        foreach (var lib in cfg.Libraries.Where(l => l.BackupImagePath is not null))
        {
            if (await _applier.RestoreAsync(lib, ct).ConfigureAwait(false))
            {
                lib.Enabled = false;
                lib.LastImagePath = null;
                restored++;
            }
        }

        return restored;
    }

    public async Task RotateAsync(PluginConfiguration cfg, CancellationToken ct)
    {
        foreach (var lib in cfg.Libraries)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!lib.Enabled)
                {
                    if (lib.BackupImagePath is not null)
                    {
                        await _applier.RestoreAsync(lib, ct).ConfigureAwait(false);
                    }

                    continue;
                }

                var candidates = _sources(lib.Source).GetCandidates(lib);
                if (candidates.Count == 0)
                {
                    continue;
                }

                await _applier.BackupIfNeededAsync(lib, ct).ConfigureAwait(false);
                var (path, next) = ImagePicker.Pick(candidates, lib.NextIndex, lib.Random, lib.LastImagePath, _rng);
                if (candidates.Count == 1 && path == lib.LastImagePath)
                {
                    continue;
                }

                if (path is null || !await _applier.ApplyAsync(lib.LibraryId, path, ct).ConfigureAwait(false))
                {
                    continue;
                }

                lib.NextIndex = next;
                lib.LastImagePath = path;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cover rotation failed for library {Library}", lib.LibraryId);
            }
        }
    }
}
