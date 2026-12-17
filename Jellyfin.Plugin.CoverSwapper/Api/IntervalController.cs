using MediaBrowser.Model.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.CoverSwapper.Api;

[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("CoverSwapper/Interval")]
public class IntervalController : ControllerBase
{
    private readonly ITaskManager _tasks;

    public IntervalController(ITaskManager tasks) => _tasks = tasks;

    /// <summary>Points the rotation task's trigger at the saved IntervalMinutes.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult Apply()
    {
        var minutes = Math.Clamp(Plugin.Instance?.Configuration.IntervalMinutes ?? 30, 1, 10080);
        var worker = _tasks.ScheduledTasks.FirstOrDefault(t => t.ScheduledTask.Key == "CoverSwapperRotate");
        if (worker is null)
        {
            return NotFound();
        }

        worker.Triggers = new[]
        {
            new TaskTriggerInfo { Type = TaskTriggerInfoType.IntervalTrigger, IntervalTicks = TimeSpan.FromMinutes(minutes).Ticks },
        };
        // A saved change (new template, sources, uploads) should show up now, not at the next timer tick.
        try
        {
            _tasks.Execute(worker, new TaskOptions());
        }
        catch (InvalidOperationException)
        {
            // already running
        }

        return NoContent();
    }
}
