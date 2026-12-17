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
    private readonly ICoverApplier _applier;

    public RestoreController(ICoverApplier applier) => _applier = applier;

    /// <summary>Restores every library that has a backed-up original cover.</summary>
    [HttpPost("RestoreOriginals")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> RestoreOriginals(CancellationToken ct)
    {
        var plugin = Plugin.Instance ?? throw new InvalidOperationException("Plugin not initialised");
        var restored = 0;
        foreach (var lib in plugin.Configuration.Libraries.Where(l => l.BackupImagePath is not null))
        {
            if (await _applier.RestoreAsync(lib, ct).ConfigureAwait(false))
            {
                restored++;
            }
        }

        plugin.SaveConfiguration();
        return restored;
    }
}
