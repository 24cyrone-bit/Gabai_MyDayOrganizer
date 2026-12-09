namespace PersonalManagement.ViewModels{
public class TaskItemViewModel
{
    public required string Id { get; init; }
    public bool IsDone { get; init; }
    public string? Note { get; init; }
    public required string Status { get; init; }
    public int SlackUsedPercent { get; init; }
    public string Name { get; set; } = "";
    public string Difficulty { get; set; } = "";
    public TimeSpan Duration { get; set; }
    public string Priority { get; set; } = "";
    public DateTime Deadline { get; set; }
    public string? RoutineSchedule { get; init; }
    public bool CanComplete { get; init; }

}
}
