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

    /// <summary>The library's titles with their scores and why each is or is not used, for whitelisting or blacklisting. The optional best (0-100) and min (0-10) queries preview unsaved settings.</summary>
    [HttpGet("{libraryId}")]
    public ActionResult Get([FromRoute] Guid libraryId, [FromQuery] int? best = null, [FromQuery] double? min = null)
        => Ok(_source.GetTitles(libraryId, best, min).Select(t => new { id = t.Id, name = t.Name, score = t.Score, status = t.Status.ToString(), source = t.Source, auto = t.AutoUsed }));
}
