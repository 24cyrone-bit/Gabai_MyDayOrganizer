using PersonalManagement.Models;

namespace PersonalManagement.Services;

public class ScheduleService(ITaskService taskService) : IScheduleService
{
    public const double UrgentSlackFraction = .25;
    private const int SlackWindowMinutes = 48 * 60;
    private const int WorkBlocks = 64;
    private const int PreferredBlocks = 16;
    private static readonly TimeSpan Block = TimeSpan.FromMinutes(15);

    public async Task<ScheduleItem> GetScheduleAsync(
        TimeSpan workStart, int preferredOffset, DateTime now,
        CancellationToken cancellationToken)
    {
        var tasks = await taskService.GetAllAsync(cancellationToken);
        return Plan(tasks, now, workStart, preferredOffset);
    }

    public static double GetSlackFraction(TimeSpan duration, DateTime deadline, DateTime now)
    {
        // ROUND UP TO 15-MINUTE BLOCKS.
        var occupiedMinutes = Math.Ceiling(duration / Block) * Block.TotalMinutes;
        // SLACK = TIME UNTIL DEADLINE MINUS TASK DURATION.
        return Math.Clamp(((deadline - now).TotalMinutes - occupiedMinutes) / SlackWindowMinutes, 0, 1);
    }

    public static ScheduleItem Plan(IEnumerable<TaskItem> tasks, DateTime now,
        TimeSpan workStart, int preferredOffset, ScheduledTask? running = null)
    {
        // ANCHOR THE 16-HOUR WORKDAY AT WAKE TIME.
        var firstDay = now.Date + workStart;
        if (firstDay > now)
            firstDay = firstDay.AddDays(-1);

        var days = new SortedDictionary<DateTime, List<ScheduledTask>>();
        if (running is not null)
        {
            var runningDay = running.Start.Date + workStart;
            if (runningDay > running.Start)
                runningDay = runningDay.AddDays(-1);
            days.Add(runningDay, [running]);
        }

        var unscheduled = new List<UnscheduledTask>();
        var ranked = tasks.Where(task => !task.IsDone)
            .Select(task =>
            {
                // COUNT THE BLOCKS NEEDED.
                var blocks = (int)Math.Ceiling(task.Duration / Block);
                var deadline = task.Deadline.ToLocalTime();
                var slack = GetSlackFraction(task.Duration, deadline, now);
                // LESS SLACK MEANS MORE DEADLINE PRESSURE.
                var cram = (1 - slack) * 60;
                var hard = task.Difficulty >= TaskDifficulty.Hard;
                // SCORE PRIORITY, DIFFICULTY, DURATION, AND DEADLINE PRESSURE.
                var score = 20 * (int)task.Priority + 8 * (int)task.Difficulty
                    + Math.Clamp(blocks, 0, 8) * 2 + cram;
                // RED ZONE REQUIRES LOW SLACK AND A HIGH SCORE.
                var redZone = slack <= UrgentSlackFraction && score >= 75;
                return new
                {
                    Task = task, Blocks = blocks, Deadline = deadline, Score = score,
                    RedZone = redZone, Rush = hard && redZone,
                    PreferredOnly = hard || task.Priority == TaskPriority.High
                };
            })
            // URGENT HARD TASKS FIRST, THEN SCORE AND EARLIEST DEADLINE.
            .OrderByDescending(task => task.Rush)
            .ThenByDescending(task => task.Score)
            .ThenBy(task => task.Deadline)
            .ThenBy(task => task.Task.Id);

        foreach (var candidate in ranked)
        {
            if (candidate.Blocks <= 0 || candidate.Blocks > TaskItem.MaxBlocks(candidate.Task.Difficulty))
            {
                unscheduled.Add(new(candidate.Task, "Duration exceeds the limit for this difficulty or is missing. Edit the task duration."));
                continue;
            }

            if (candidate.Deadline <= now)
            {
                unscheduled.Add(new(candidate.Task, "Deadline has passed."));
                continue;
            }

            // HIGH PRIORITY, HARD, AND DEEP FOCUS REQUIRE FOCUS HOURS.
            var firstBlock = candidate.PreferredOnly ? preferredOffset : 0;
            var endBlock = candidate.PreferredOnly ? preferredOffset + PreferredBlocks : WorkBlocks;
            var placed = false;

            for (var day = firstDay; day < candidate.Deadline && !placed; day = day.AddDays(1))
            {
                days.TryGetValue(day, out var bookings);
                // SKIP PAST BLOCKS.
                var firstFutureBlock = (int)Math.Ceiling((now - day) / Block);
                for (var slot = Math.Max(firstBlock, firstFutureBlock); slot + candidate.Blocks <= endBlock; slot++)
                {
                    // CHECK THAT THE SLOT ENDS BY THE DEADLINE.
                    var start = day + Block * slot;
                    var end = start + Block * candidate.Blocks;
                    if (end > candidate.Deadline)
                        break;
                    // SKIP OVERLAPS. BACK-TO-BACK TASKS ARE OK.
                    if (bookings?.Any(task => start < task.Start + Block * task.Blocks && task.Start < end) == true)
                        continue;

                    if (bookings is null)
                    {
                        bookings = [];
                        days.Add(day, bookings);
                    }
                    // TAKE THE FIRST VALID SLOT.
                    bookings.Add(new(candidate.Task, start, candidate.Blocks, candidate.RedZone));
                    placed = true;
                    break;
                }
            }

            if (!placed)
            {
                var reason = candidate.Task.Priority == TaskPriority.High
                    ? "High Priority tasks cannot be crammed"
                    : candidate.PreferredOnly
                        ? $"{(candidate.Task.Difficulty == TaskDifficulty.DeepFocus ? "Deep focus" : "Hard")} tasks need an uninterrupted slot during Focus Hours before the deadline."
                        : "No contiguous working slot before the deadline.";
                unscheduled.Add(new(candidate.Task, reason));
            }
        }

        return new(days.Select(day => new ScheduleDay(day.Key, day.Value.OrderBy(task => task.Start).ToList())).ToList(),
            unscheduled, preferredOffset);
    }
}
