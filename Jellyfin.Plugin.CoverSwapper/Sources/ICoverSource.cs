using Jellyfin.Plugin.CoverSwapper.Configuration;

namespace Jellyfin.Plugin.CoverSwapper.Sources;

public interface ICoverSource
{
    IReadOnlyList<string> GetCandidates(LibrarySetting library);
}
