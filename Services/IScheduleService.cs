using PersonalManagement.Models;

namespace PersonalManagement.Services;

public interface IScheduleService
{
    Task<ScheduleItem> GetScheduleAsync(
        TimeSpan workStart, int preferredOffset, DateTime now,
        CancellationToken cancellationToken, DateOnly? selectedDate = null);
}
