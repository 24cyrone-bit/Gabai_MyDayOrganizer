using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using PersonalManagement.Services;
using PersonalManagement.Models;
using PersonalManagement.ViewModels;

namespace PersonalManagement.Controllers;

[RequireAccount]
public class ScheduleController(IScheduleService scheduleService, ITaskService taskService) : Controller
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? workStart, int preferredOffset = 8,
        DateOnly? date = null, bool timeline = false, string? taskId = null,
        CancellationToken cancellationToken = default)
    {
        if (date == DateOnly.MinValue || date == DateOnly.MaxValue)
            return BadRequest();

        if (!TimeSpan.TryParseExact(workStart, @"hh\:mm", CultureInfo.InvariantCulture, out var start)
            || start.TotalMinutes % 15 != 0)
            start = TimeSpan.FromHours(8);

        var demo = DemoClock.IsDemo(HttpContext.Session);
        var now = DemoClock.Now(HttpContext.Session);
        if (demo)
        {
            var hours = DemoClock.GetHours(Request);
            var tasks = await taskService.GetAllAsync(cancellationToken);
            var replay = DemoSchedule.Replay(tasks, now, hours.Wake, hours.FocusOffset, date);
            return Display(replay.Plan, hours.Wake, SelectDate(replay.Plan, hours.Wake, now, date, taskId),
                timeline, now, replay.Activity);
        }

        var plan = await scheduleService.GetScheduleAsync(
            start, Math.Clamp(preferredOffset, 0, 48), now, cancellationToken, date);
        return Display(plan, start, SelectDate(plan, start, now, date, taskId), timeline);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Playback(string command)
    {
        if (!DemoClock.IsDemo(HttpContext.Session))
            return StatusCode(StatusCodes.Status403Forbidden);
        if (command is not ("play" or "pause" or "reset"))
            return BadRequest();

        DemoClock.Control(HttpContext.Session, command);
        return NoContent();
    }

    private static DateOnly SelectDate(ScheduleItem plan, TimeSpan wake, DateTime now, DateOnly? date, string? taskId)
    {
        if (date.HasValue)
            return date.Value;

        if (ObjectId.TryParse(taskId, out var id))
        {
            var taskDay = plan.Days.FirstOrDefault(day => day.Tasks.Any(entry => entry.Task.Id == id));
            if (taskDay is not null)
                return DateOnly.FromDateTime(taskDay.Start);
        }

        return DateOnly.FromDateTime(now.Subtract(wake));
    }

    private IActionResult Display(ScheduleItem plan, TimeSpan start, DateOnly selected, bool timeline,
        DateTime? simulationTime = null, IReadOnlyList<DemoActivity>? activity = null)
    {
        if (selected == DateOnly.MinValue || selected == DateOnly.MaxValue)
            return BadRequest();

        var dayStart = selected.ToDateTime(TimeOnly.MinValue).Add(start);
        var day = plan.Days.FirstOrDefault(day => day.Start == dayStart) ?? new ScheduleDay(dayStart, []);
        var page = new SchedulePageViewModel(selected, day, plan, simulationTime,
            simulationTime.HasValue && DemoClock.IsPlaying(HttpContext.Session), activity);
        return timeline ? PartialView("_ScheduleResults", page) : View("Index", page);
    }
}
