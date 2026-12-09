namespace PersonalManagement.ViewModels
{
    public class TaskPageViewModel
    {
        public AddTaskInput Input { get; init; } = new();
        public required IReadOnlyList<TaskItemViewModel> Tasks { get; init; }
    }
}
