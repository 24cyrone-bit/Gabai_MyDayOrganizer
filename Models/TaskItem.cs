using System.ComponentModel.DataAnnotations;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace PersonalManagement.Models
{
    public enum TaskDifficulty { Easy, Medium, Hard, [Display(Name = "Deep focus")] DeepFocus }
    public enum TaskPriority { Low, Medium, High }
    public enum TaskKind { Flexible, Routine }

    // Older task documents can still contain the retired Group field.
    [BsonIgnoreExtraElements]
    public class TaskItem
    {
        public ObjectId Id { get; set; }
        public ObjectId? OwnerId { get; set; }
        public string Name { get; set; } = "";
        public string? Note { get; set; }
        public TaskDifficulty Difficulty { get; set; }
        public TimeSpan Duration { get; set; }
        public TaskPriority Priority { get; set; }
        public DateTime Deadline { get; set; }
        public bool IsDone { get; set; }
        public TaskKind Kind { get; set; }
        public int RoutineStartMinutes { get; set; }
        public DayOfWeek[] RoutineDays { get; set; } = [];
        public string[] CompletedRoutineDates { get; set; } = [];

        public bool IsRoutine => Kind == TaskKind.Routine;

        public static string RoutineDateKey(DateTime date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        public static int MaxBlocks(TaskDifficulty difficulty) => difficulty switch
        {
            TaskDifficulty.Easy => 1,
            TaskDifficulty.Medium => 2,
            TaskDifficulty.Hard => 4,
            TaskDifficulty.DeepFocus => 8,
            _ => 0
        };
    }
}
