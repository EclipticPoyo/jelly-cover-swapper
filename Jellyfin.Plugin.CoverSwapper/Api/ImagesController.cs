using Jellyfin.Plugin.CoverSwapper.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("CoverSwapper/Images")]
public class ImagesController : ControllerBase
{
    private readonly ImageStore _store;

    public ImagesController(ImageStore store) => _store = store;

    /// <summary>Uploads one image or a zip of images as the raw request body.</summary>
    [HttpPost("{libraryId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Upload([FromRoute] Guid libraryId, CancellationToken ct)
    {
        // The file is buffered in memory (zip limit 100 MB) so it can be validated before anything is written.
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > ImageStore.MaxZipBytes)
            {
                return BadRequest("The file is larger than 100 MB.");
            }
        }

        var (added, error) = _store.Add(libraryId, ms);
        return added == 0 && error is not null ? BadRequest(error) : Ok(new { added, warning = error });
    }

    [HttpGet("{libraryId}")]
    public ActionResult<IReadOnlyList<string>> List([FromRoute] Guid libraryId)
        => Ok(_store.List(libraryId).Select(Path.GetFileName).ToList());

    [HttpGet("{libraryId}/{name}/Thumb")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult Thumb([FromRoute] Guid libraryId, [FromRoute] string name)
    {
        var jpg = _store.Thumb(libraryId, name);
        return jpg is null ? NotFound() : File(jpg, "image/jpeg");
    }

    [HttpDelete("{libraryId}/{name}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult Delete([FromRoute] Guid libraryId, [FromRoute] string name)
        => _store.Delete(libraryId, name) ? NoContent() : NotFound();
}
