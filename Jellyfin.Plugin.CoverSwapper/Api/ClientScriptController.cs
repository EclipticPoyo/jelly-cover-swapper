using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Route("CoverSwapper")]
public class ClientScriptController : ControllerBase
{
    /// <summary>Which libraries changed after the given time (Unix ms), for a client that missed the live message.</summary>
    [HttpGet("Changes")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult Changes([FromQuery] long since)
        => Ok(new { now = Services.SwapLog.Now(), ids = Services.SwapLog.Since(since).Select(g => g.ToString("N")) });

    /// <summary>The optional script that makes the web client redraw a swapped cover without a reload.</summary>
    [HttpGet("client.js")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult Script()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("Jellyfin.Plugin.CoverSwapper.Configuration.clientScript.js");
        if (stream is null)
        {
            return NotFound();
        }

        using var reader = new StreamReader(stream);
        Response.Headers.CacheControl = "no-cache";
        return Content(reader.ReadToEnd(), "application/javascript");
    }
}
