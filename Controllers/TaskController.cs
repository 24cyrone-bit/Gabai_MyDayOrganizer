using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using PersonalManagement.Models;
using PersonalManagement.Services;
using PersonalManagement.ViewModels;

namespace PersonalManagement.Controllers
{
    [RequireAccount]
    public class TaskController(ITaskService taskService) : Controller
    {
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
            View(await BuildPageAsync(new AddTaskInput(), cancellationToken));

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Progress(CancellationToken cancellationToken)
        {
            var page = await BuildPageAsync(new AddTaskInput(), cancellationToken);
            var demoTime = DemoClock.IsDemo(HttpContext.Session)
                ? ((DateTime)ViewData["TaskNow"]!).ToString("MMM d, yyyy h:mm tt")
                : null;
            return Json(new
            {
                demoTime,
                tasks = page.Tasks.Select(task => new { task.Id, task.Status, task.SlackUsedPercent, task.CanComplete })
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddTask(AddTaskInput input, CancellationToken cancellationToken)
        {
            // Check that the combined deadline date and time are in the future.
            if (input.Kind == TaskKind.Flexible && input.DeadlineDate is DateOnly date && input.DeadlineTime is TimeOnly time
                && date.ToDateTime(time) <= DemoClock.Now(HttpContext.Session))
                ModelState.AddModelError("Input.DeadlineTime", "Choose a deadline in the future.");

            if (!ModelState.IsValid)
                return View(nameof(Index), await BuildPageAsync(input, cancellationToken));

            await taskService.AddAsync(ToTask(input), cancellationToken);
            return TaskChanged("Task added.");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id, bool fromSchedule, CancellationToken cancellationToken)
        {
            if (!ObjectId.TryParse(id, out var taskId))
                return NotFound();

            var task = await taskService.FindAsync(taskId, cancellationToken);
            if (task is null)
                return NotFound();

            // Convert the stored deadline to local time for the edit form.
            var deadline = task.Deadline.ToLocalTime();
            return View(new TaskEditViewModel
            {
                Id = id,
                FromSchedule = fromSchedule,
                Input = new AddTaskInput
                {
                    Name = task.Name,
                    Note = task.Note,
                    Difficulty = task.Difficulty,
                    // Round stored durations up to whole minutes for the form.
                    DurationMinutes = (int)Math.Ceiling(task.Duration.TotalMinutes),
                    Priority = task.Priority,
                    Kind = task.Kind,
                    RoutineTime = task.IsRoutine ? TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(task.RoutineStartMinutes)) : null,
                    RoutineDays = task.RoutineDays,
                    DeadlineDate = task.IsRoutine ? null : DateOnly.FromDateTime(deadline),
                    // Ask for a new time when an older deadline falls between quarter-hour slots.
                    DeadlineTime = !task.IsRoutine && deadline.TimeOfDay.Ticks % TimeSpan.FromMinutes(15).Ticks == 0
                        ? TimeOnly.FromDateTime(deadline)
                        : null
                }
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, bool fromSchedule, AddTaskInput input, CancellationToken cancellationToken)
        {
            if (!ObjectId.TryParse(id, out var taskId))
                return NotFound();

            if (!ModelState.IsValid)
                return View(new TaskEditViewModel { Id = id, FromSchedule = fromSchedule, Input = input });

            var task = ToTask(input);
            task.Id = taskId;
            if (!await taskService.UpdateAsync(task, cancellationToken))
                return NotFound();

            return TaskChanged("Task updated.", fromSchedule ? id : null);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDone(string id, CancellationToken cancellationToken)
        {
            if (!ObjectId.TryParse(id, out var taskId))
                return NotFound();

            return await taskService.MarkDoneAsync(taskId, cancellationToken) ? TaskChanged("Task marked as done.") : NotFound();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
        {
            if (!ObjectId.TryParse(id, out var taskId))
                return NotFound();

            return await taskService.DeleteAsync(taskId, cancellationToken) ? TaskChanged("Task deleted.") : NotFound();
        }

        private IActionResult TaskChanged(string message, string? scheduledTaskId = null)
        {
            TempData["TaskMessage"] = message;
            return scheduledTaskId is null
                ? RedirectToAction(nameof(Index))
                : RedirectToAction("Index", "Schedule", new { taskId = scheduledTaskId });
        }

        private static TaskItem ToTask(AddTaskInput input) => new()
        {
            Name = input.Name.Trim(),
            Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
            Difficulty = input.Difficulty,
            // Convert the entered minutes to the stored duration.
            Duration = TimeSpan.FromMinutes(input.DurationMinutes!.Value),
            Priority = input.Priority,
            Kind = input.Kind,
            RoutineStartMinutes = input.RoutineTime is TimeOnly start ? (int)start.ToTimeSpan().TotalMinutes : 0,
            RoutineDays = input.Kind == TaskKind.Routine ? input.RoutineDays.Distinct().ToArray() : [],
            // Combine the local date and time and store the deadline in UTC.
            Deadline = input.Kind == TaskKind.Routine ? DateTime.UnixEpoch
                : input.DeadlineDate!.Value.ToDateTime(input.DeadlineTime!.Value).ToUniversalTime()
        };

        private async Task<TaskPageViewModel> BuildPageAsync(AddTaskInput input, CancellationToken cancellationToken)
        {
            var tasks = await taskService.GetAllAsync(cancellationToken);
            var now = DemoClock.Now(HttpContext.Session);
            ViewData["TaskNow"] = now;
            var hours = DemoClock.GetHours(Request);
            var finished = DemoClock.IsDemo(HttpContext.Session)
                ? DemoSchedule.Replay(tasks, now, hours.Wake, hours.FocusOffset).Finished
                : null;

            return new TaskPageViewModel
            {
                Input = input,
                Tasks = tasks.Select(task =>
                {
                    var deadline = task.Deadline.ToLocalTime();
                    // Calculate how much time remains after reserving the task duration.
                    var slack = ScheduleService.GetSlackFraction(task.Duration, deadline, now);
                    // Check completion first, then the deadline and urgency threshold.
                    var routineDone = task.IsRoutine && task.CompletedRoutineDates.Contains(TaskItem.RoutineDateKey(now));
                    var status = task.IsRoutine ? routineDone ? "Done today" : "Routine"
                        : task.IsDone || finished?.Contains(task.Id) == true ? "Done"
                        : deadline <= now ? "Missed"
                        : slack <= ScheduleService.UrgentSlackFraction ? "Urgent"
                        : "Required";

                    return new TaskItemViewModel
                    {
                        Id = task.Id.ToString(),
                        IsDone = task.IsDone,
                        Name = task.Name,
                        Note = task.Note,
                        Difficulty = task.Difficulty == TaskDifficulty.DeepFocus ? "Deep focus" : task.Difficulty.ToString(),
                        Duration = task.Duration,
                        Priority = task.Priority.ToString(),
                        Deadline = deadline,
                        RoutineSchedule = task.IsRoutine
                            ? $"{TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(task.RoutineStartMinutes)):h:mm tt} · {string.Join(", ", task.RoutineDays.OrderBy(day => ((int)day + 6) % 7))}"
                            : null,
                        CanComplete = task.IsRoutine ? !routineDone && task.RoutineDays.Contains(now.DayOfWeek) : !task.IsDone,
                        Status = status,
                        // Show how much deadline slack has been used, filling the bar as time runs out.
                        SlackUsedPercent = status == "Done" ? 100 : (int)Math.Round((1 - slack) * 100)
                    };
                }).ToList()
            };
        }
    }
}
