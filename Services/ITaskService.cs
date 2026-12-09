using MongoDB.Bson;
using PersonalManagement.Models;
namespace PersonalManagement.Services
{
    public interface ITaskService
    {
        Task AddAsync(TaskItem task, CancellationToken cancellationToken);
        Task<List<TaskItem>> GetAllAsync(CancellationToken cancellationToken);
        Task<TaskItem?> FindAsync(ObjectId id, CancellationToken cancellationToken);
        Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken);
        Task<bool> MarkDoneAsync(ObjectId id, CancellationToken cancellationToken);
        Task<bool> DeleteAsync(ObjectId id, CancellationToken cancellationToken);
    }
}
