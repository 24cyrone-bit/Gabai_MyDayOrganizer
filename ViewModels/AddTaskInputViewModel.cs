using System.ComponentModel.DataAnnotations;
using PersonalManagement.Models;

namespace PersonalManagement.ViewModels
{
    public class AddTaskInput : IValidatableObject
    {
        [Required, StringLength(100)]
        public string Name { get; set; } = "";

        [StringLength(1000)]
        public string? Note { get; set; }

        [EnumDataType(typeof(TaskDifficulty))]
        public TaskDifficulty Difficulty { get; set; }

        [Required, Range(15, 120)]
        public int? DurationMinutes { get; set; } = 15;

        [EnumDataType(typeof(TaskPriority))]
        public TaskPriority Priority { get; set; } = TaskPriority.Medium;

        [EnumDataType(typeof(TaskKind))]
        public TaskKind Kind { get; set; }

        public TimeOnly? RoutineTime { get; set; }
        public DayOfWeek[] RoutineDays { get; set; } = [];

        public DateOnly? DeadlineDate { get; set; }

        public TimeOnly? DeadlineTime { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Kind == TaskKind.Routine)
            {
                if (RoutineTime is not TimeOnly start || start.Ticks % TimeSpan.FromMinutes(15).Ticks != 0)
                    yield return new ValidationResult("Choose a routine start time on a 15-minute boundary.", [nameof(RoutineTime)]);
                if (RoutineDays.Length == 0 || RoutineDays.Any(day => !Enum.IsDefined(day)))
                    yield return new ValidationResult("Choose at least one day for the routine.", [nameof(RoutineDays)]);
            }
            else
            {
                if (DeadlineDate is null)
                    yield return new ValidationResult("Choose a deadline date.", [nameof(DeadlineDate)]);
                if (DeadlineTime is not TimeOnly time || time.Ticks % TimeSpan.FromMinutes(15).Ticks != 0)
                    yield return new ValidationResult("Choose a deadline time on a 15-minute boundary.", [nameof(DeadlineTime)]);
            }

            if (DurationMinutes is int minutes && (minutes % 15 != 0 || minutes > TaskItem.MaxBlocks(Difficulty) * 15))
                yield return new ValidationResult(
                    $"Use 15-minute increments, up to {TaskItem.MaxBlocks(Difficulty) * 15} minutes for {Difficulty}.",
                    [nameof(DurationMinutes)]);
        }

    }
}
