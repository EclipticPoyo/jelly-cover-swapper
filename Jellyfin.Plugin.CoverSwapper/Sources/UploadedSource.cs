using Jellyfin.Plugin.CoverSwapper.Configuration;
using Jellyfin.Plugin.CoverSwapper.Images;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

/// <summary>Candidates are the images uploaded for the library.</summary>
public class UploadedSource : ICoverSource
{
    private readonly ImageStore _store;

    public UploadedSource(ImageStore store) => _store = store;

    public IReadOnlyList<string> GetCandidates(LibrarySetting library) => _store.List(library.LibraryId);
}
