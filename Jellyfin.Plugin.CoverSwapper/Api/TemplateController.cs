using Jellyfin.Plugin.CoverSwapper.Templates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("CoverSwapper/Template")]
public class TemplateController : ControllerBase
{
    private readonly TemplateService _service;

    public TemplateController(TemplateService service) => _service = service;

    /// <summary>Uploads a .coverswap file as the raw request body.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Upload(CancellationToken ct)
    {
        using var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await Request.Body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > TemplateParser.MaxZipBytes)
            {
                return BadRequest("The template file is larger than 20 MB.");
            }
        }

        var error = _service.TryUpload(ms);
        return error is null ? NoContent() : BadRequest(error);
    }

    [HttpGet("Preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult Preview()
    {
        var png = _service.Preview();
        return png is null ? NotFound() : File(png, "image/png");
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult Remove()
    {
        _service.Delete();
        return NoContent();
    }
}
