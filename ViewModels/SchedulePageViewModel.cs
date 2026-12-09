using PersonalManagement.Models;
using PersonalManagement.Services;

namespace PersonalManagement.ViewModels;

public record SchedulePageViewModel(DateOnly Date, ScheduleDay Day, ScheduleItem Plan, DateTime? SimulationTime = null, bool SimulationPlaying = false,
    IReadOnlyList<DemoActivity>? Activity = null);
