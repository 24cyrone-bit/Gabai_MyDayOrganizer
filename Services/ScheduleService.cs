using PersonalManagement.Models;

namespace PersonalManagement.Services;

public class ScheduleService(ITaskService taskService) : IScheduleService
{
    public const double UrgentSlackFraction = .25;
    private const int SlackWindowMinutes = 48 * 60;
    private const int WorkBlocks = 64;
    private const int FocusBlocks = 16;
    private static readonly TimeSpan Block = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan StartGracePeriod = TimeSpan.FromHours(2);

    public async Task<ScheduleItem> GetScheduleAsync(
        TimeSpan workStart, int preferredOffset, DateTime now,
        CancellationToken cancellationToken, DateOnly? selectedDate = null)
    {
        var tasks = await taskService.GetAllAsync(cancellationToken);
        // Give users two hours before the first live booking. Demo replay controls its own start times.
        return Plan(tasks, now, workStart, preferredOffset, earliestStart: now + StartGracePeriod, selectedDate: selectedDate);
    }

    public static double GetSlackFraction(TimeSpan duration, DateTime deadline, DateTime now)
    {
        // ROUND UP TO 15-MINUTE BLOCKS.
        var occupiedMinutes = Math.Ceiling(duration / Block) * Block.TotalMinutes;
        // SLACK = TIME UNTIL DEADLINE MINUS TASK DURATION.
        return Math.Clamp(((deadline - now).TotalMinutes - occupiedMinutes) / SlackWindowMinutes, 0, 1);
    }

    public static ScheduleItem Plan(IEnumerable<TaskItem> tasks, DateTime now,
        TimeSpan workStart, int preferredOffset, ScheduledTask? running = null, DateTime? earliestStart = null,
        DateOnly? selectedDate = null)
    {
        var startCutoff = earliestStart ?? now;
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
        var activeTasks = tasks.Where(task => task.IsRoutine || !task.IsDone).ToList();
        var routines = activeTasks.Where(task => task.IsRoutine).OrderBy(task => task.Id).ToList();
        var populatedDays = new HashSet<DateTime>();
        var shownDay = selectedDate?.ToDateTime(TimeOnly.MinValue).Add(workStart) ?? firstDay;

        void ReserveRoutines(DateTime day)
        {
            if (routines.Count == 0 || !populatedDays.Add(day))
                return;

            foreach (var task in routines)
            {
                var start = day.Date.AddMinutes(task.RoutineStartMinutes);
                if (start < day)
                    start = start.AddDays(1);
                if (!task.RoutineDays.Contains(start.DayOfWeek)
                    || task.CompletedRoutineDates.Contains(TaskItem.RoutineDateKey(start)))
                    continue;

                var blocks = (int)Math.Ceiling(task.Duration / Block);
                var end = start + Block * blocks;
                if (end <= now)
                    continue;

                days.TryGetValue(day, out var bookings);
                var reason = blocks <= 0 || blocks > TaskItem.MaxBlocks(task.Difficulty) ? "its duration is invalid"
                    : end > day + Block * WorkBlocks ? "it falls outside your work hours"
                    : bookings?.Any(booking => start < booking.Start + Block * booking.Blocks && booking.Start < end) == true
                        ? "it overlaps another booking" : null;
                if (reason is not null)
                {
                    if (day == shownDay)
                        unscheduled.Add(new(task, $"The routine set for {start:h:mm tt} couldn’t be placed because {reason}."));
                    continue;
                }

                if (bookings is null)
                {
                    bookings = [];
                    days.Add(day, bookings);
                }
                bookings.Add(new(task, start, blocks, false));
            }
        }

        // Surface upcoming routines even when there are no flexible tasks to place.
        for (var offset = 0; offset < 7; offset++)
            ReserveRoutines(firstDay.AddDays(offset));
        ReserveRoutines(shownDay);

        var ranked = activeTasks.Where(task => !task.IsRoutine)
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
                    RedZone = redZone, Rush = hard && redZone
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

            var placed = false;
            var blockedByGracePeriod = false;

            for (var day = firstDay; day < candidate.Deadline && !placed; day = day.AddDays(1))
            {
                ReserveRoutines(day);
                days.TryGetValue(day, out var bookings);
                // Check future blocks so we can tell when the grace period rules out an otherwise valid slot.
                var firstFutureBlock = (int)Math.Ceiling((now - day) / Block);
                for (var slot = Math.Max(0, firstFutureBlock); slot + candidate.Blocks <= WorkBlocks; slot++)
                {
                    // CHECK THAT THE SLOT ENDS BY THE DEADLINE.
                    var start = day + Block * slot;
                    var end = start + Block * candidate.Blocks;
                    if (end > candidate.Deadline)
                        break;
                    // SKIP OVERLAPS. BACK-TO-BACK TASKS ARE OK.
                    if (bookings?.Any(task => start < task.Start + Block * task.Blocks && task.Start < end) == true)
                        continue;

                    if (start < startCutoff)
                    {
                        blockedByGracePeriod = true;
                        continue;
                    }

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
                if (blockedByGracePeriod)
                {
                    unscheduled.Add(new(candidate.Task,
                        $"When the schedule was checked at {now:h:mm tt}, the task was due at {candidate.Deadline:h:mm tt}. " +
                        "To avoid cramming, place tasks 2 hours in advance."));
                    continue;
                }

                unscheduled.Add(new(candidate.Task, "There’s no uninterrupted time for this task before its deadline. Try moving the deadline later."));
            }
        }

        return new(days.Select(day => new ScheduleDay(day.Key,
                PreferFocusHours(day.Key, day.Value, preferredOffset, startCutoff, running)
                    .OrderBy(task => task.Start).ToList())).ToList(),
            unscheduled, preferredOffset);
    }

    private static bool PrefersFocus(ScheduledTask booking) =>
        booking.Task.Priority == TaskPriority.High || booking.Task.Difficulty >= TaskDifficulty.Hard;

    private static List<ScheduledTask> PreferFocusHours(DateTime day, List<ScheduledTask> bookings,
        int focusOffset, DateTime startCutoff, ScheduledTask? running)
    {
        var focusStart = day + Block * focusOffset;
        var focusEnd = focusStart + Block * FocusBlocks;
        bool InsideFocus(ScheduledTask booking) =>
            booking.Start >= focusStart && booking.Start + Block * booking.Blocks <= focusEnd;
        bool OverlapsFocus(ScheduledTask booking) =>
            booking.Start < focusEnd && booking.Start + Block * booking.Blocks > focusStart;

        // Keep earliest placements unless flexible work is using time that a harder task could use.
        bool Fixed(ScheduledTask booking) => booking == running || booking.Task.IsRoutine;
        if (!bookings.Any(booking => !Fixed(booking) && PrefersFocus(booking) && !InsideFocus(booking))
            || !bookings.Any(booking => !Fixed(booking) && !PrefersFocus(booking) && OverlapsFocus(booking)))
            return bookings;

        var revised = bookings.Where(Fixed).ToList();
        var firstSlot = Math.Max(0, (int)Math.Ceiling((startCutoff - day) / Block));
        foreach (var booking in bookings.Where(booking => !Fixed(booking)).OrderByDescending(PrefersFocus))
        {
            var deadline = booking.Task.Deadline.ToLocalTime();
            var slots = Enumerable.Range(firstSlot, Math.Max(0, WorkBlocks - booking.Blocks - firstSlot + 1));
            if (PrefersFocus(booking))
                slots = slots.OrderByDescending(slot => slot >= focusOffset && slot + booking.Blocks <= focusOffset + FocusBlocks);

            var start = slots.Select(slot => (DateTime?)(day + Block * slot)).FirstOrDefault(candidate =>
            {
                var end = candidate!.Value + Block * booking.Blocks;
                return end <= deadline && !revised.Any(other =>
                    candidate.Value < other.Start + Block * other.Blocks && other.Start < end);
            });
            if (start is null)
                return bookings;

            revised.Add(booking with { Start = start.Value });
        }

        int PreferredInFocus(List<ScheduledTask> plan) => plan.Count(booking => PrefersFocus(booking) && InsideFocus(booking));
        return PreferredInFocus(revised) > PreferredInFocus(bookings) ? revised : bookings;
    }
}
