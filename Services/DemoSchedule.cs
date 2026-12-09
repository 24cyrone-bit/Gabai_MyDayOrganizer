using MongoDB.Bson;
using PersonalManagement.Models;

namespace PersonalManagement.Services;

public record DemoActivity(string Name, DateTime At, DateTime? PreviousStart, DateTime? NewStart);

public record DemoSchedule(ScheduleItem Plan, IReadOnlySet<ObjectId> Finished, IReadOnlyList<DemoActivity> Activity)
{
    public static DemoSchedule Replay(IReadOnlyList<TaskItem> tasks, DateTime now, TimeSpan wake, int focusOffset, DateOnly? selectedDate = null)
    {
        var finished = new HashSet<ObjectId>();
        var activity = new List<DemoActivity>();
        var remaining = tasks.Where(task => task.IsRoutine || !task.IsDone).ToDictionary(task => task.Id);
        var previous = new Dictionary<ObjectId, DateTime>();
        ScheduledTask? running = null;
        ScheduleItem plan = new([], [], focusOffset);
        var block = TimeSpan.FromMinutes(15);
        var executionStarts = DemoClock.Epoch.AddHours(2);

        // Replay each quarter-hour so the outcome is independent of refresh frequency.
        for (var tick = DemoClock.Epoch; tick <= now; tick += block)
        {
            if (running is not null && running.Start + block * running.Blocks <= tick)
            {
                finished.Add(running.Task.Id);
                activity.Add(new(running.Task.Name, tick, null, null));
                running = null;
            }

            plan = ScheduleService.Plan(remaining.Values, tick, wake, focusOffset, running, selectedDate: selectedDate);
            var placements = plan.Days.SelectMany(day => day.Tasks)
                .Where(task => !task.Task.IsRoutine && remaining.ContainsKey(task.Task.Id))
                .ToDictionary(task => task.Task.Id);

            foreach (var (id, placement) in placements)
                if (previous.TryGetValue(id, out var before) && before != placement.Start)
                    activity.Add(new(placement.Task.Name, tick, before, placement.Start));

            previous = placements.ToDictionary(entry => entry.Key, entry => entry.Value.Start);
            // Let the first two simulated hours demonstrate replanning before work begins.
            if (running is null && tick >= executionStarts)
            {
                running = placements.Values.FirstOrDefault(task => task.Start == tick);
                if (running is not null)
                    remaining.Remove(running.Task.Id);
            }
        }

        return new(plan, finished, activity.AsEnumerable().Reverse().Take(20).ToList());
    }
}
