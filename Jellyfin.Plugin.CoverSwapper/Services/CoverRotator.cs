using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Rendering;
using Jellyfin.Plugin.CoverSwapper.Selection;
using Jellyfin.Plugin.CoverSwapper.Sources;
using Jellyfin.Plugin.CoverSwapper.Templates;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.CoverSwapper.Services;

public class CoverRotator
{
    private readonly ICoverApplier _applier;
    private readonly Func<SourceKind, ICoverSource> _sources;
    private readonly ILogger<CoverRotator> _logger;
    private readonly Random _rng;
    private readonly ICoverCompositor? _compositor;
    private readonly Func<TemplateFile?>? _template;
    private readonly Func<Guid, string?>? _libraryName;
    private readonly string? _compositeDir;

    public CoverRotator(
        ICoverApplier applier,
        Func<SourceKind, ICoverSource> sources,
        ILogger<CoverRotator> logger,
        Random rng,
        ICoverCompositor? compositor = null,
        Func<TemplateFile?>? template = null,
        Func<Guid, string?>? libraryName = null,
        string? compositeDir = null)
    {
        _compositor = compositor;
        _template = template;
        _libraryName = libraryName;
        _compositeDir = compositeDir;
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

    // The path to apply: a composite with the template when the library asks for one and everything is in place, else the plain image.
    private string ComposeIfWanted(PluginConfiguration cfg, LibrarySetting lib, string path)
    {
        if (!cfg.ApplyTemplateToAll || lib.Source != SourceKind.ContentArtwork || _compositor is null || _compositeDir is null)
        {
            return path;
        }

        var template = _template?.Invoke();
        if (template is null)
        {
            return path;
        }

        var name = _libraryName?.Invoke(lib.LibraryId);
        if (string.IsNullOrWhiteSpace(name))
        {
            _logger.LogWarning("Library {Library} has no name available for the template; using plain artwork", lib.LibraryId);
            return path;
        }

        try
        {
            var outPath = Path.Combine(_compositeDir, lib.LibraryId + ".png");
            _compositor.Compose(path, template, name, outPath);
            return outPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Composing the cover for library {Library} failed; using plain artwork", lib.LibraryId);
            return path;
        }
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

                if (path is null || !await _applier.ApplyAsync(lib.LibraryId, ComposeIfWanted(cfg, lib, path), ct).ConfigureAwait(false))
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
