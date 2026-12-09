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

        [Required]
        public DateOnly? DeadlineDate { get; set; }

        [Required]
        public TimeOnly? DeadlineTime { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (DeadlineTime is TimeOnly time && time.Ticks % TimeSpan.FromMinutes(15).Ticks != 0)
                yield return new ValidationResult("Choose a deadline time on a 15-minute boundary.", [nameof(DeadlineTime)]);

            if (DurationMinutes is int minutes && (minutes % 15 != 0 || minutes > TaskItem.MaxBlocks(Difficulty) * 15))
                yield return new ValidationResult(
                    $"Use 15-minute increments, up to {TaskItem.MaxBlocks(Difficulty) * 15} minutes for {Difficulty}.",
                    [nameof(DurationMinutes)]);
        }

    }
}
