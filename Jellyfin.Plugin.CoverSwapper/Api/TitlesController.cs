using Jellyfin.Plugin.CoverSwapper.Sources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("CoverSwapper/Titles")]
public class TitlesController : ControllerBase
{
    private readonly ContentArtworkSource _source;

    public TitlesController(ContentArtworkSource source) => _source = source;

    /// <summary>The library's titles with their scores and whether each is in the best X%, for choosing which to skip.</summary>
    [HttpGet("{libraryId}")]
    public ActionResult Get([FromRoute] Guid libraryId)
        => Ok(_source.GetTitles(libraryId).Select(t => new { id = t.Id, name = t.Name, score = t.Score, inBest = t.InBest }));
}
