namespace PersonalManagement.Models;

public record ScheduledTask(TaskItem Task, DateTime Start, int Blocks, bool RedZone);
public record UnscheduledTask(TaskItem Task, string Reason);
public record ScheduleDay(DateTime Start, IReadOnlyList<ScheduledTask> Tasks);
public record ScheduleItem(
    IReadOnlyList<ScheduleDay> Days,
    IReadOnlyList<UnscheduledTask> Unscheduled,
    int PreferredOffset);
