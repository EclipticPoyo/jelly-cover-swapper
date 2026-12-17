using Jellyfin.Plugin.CoverSwapper.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("CoverSwapper")]
public class RestoreController : ControllerBase
{
    private readonly CoverRotator _rotator;

    public RestoreController(CoverRotator rotator) => _rotator = rotator;

    /// <summary>Restores every library that has a backed-up original cover and disables rotation for it.</summary>
    [HttpPost("RestoreOriginals")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> RestoreOriginals(CancellationToken ct)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
        var restored = await _rotator.RestoreAllAsync(plugin.Configuration, ct).ConfigureAwait(false);
        plugin.SaveConfiguration();
        return restored;
    }
}
