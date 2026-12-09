namespace PersonalManagement.ViewModels
{
    public class TaskEditViewModel
    {
        public required string Id { get; init; }
        public bool FromSchedule { get; init; }
        public required AddTaskInput Input { get; init; }
    }
}
