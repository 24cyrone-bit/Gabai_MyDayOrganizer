using MongoDB.Bson;
using MongoDB.Driver;
using PersonalManagement.Models;

namespace PersonalManagement.Services
{
    public class TaskService : ITaskService, IDisposable
    {
        private readonly MongoClient _client;
        private readonly IMongoCollection<TaskItem> _regularTasks;
        private readonly IMongoCollection<TaskItem> _demoTasks;
        private readonly IHttpContextAccessor _context;
        private ISession Session => _context.HttpContext?.Session
            ?? throw new InvalidOperationException("A signed-in account is required to access tasks.");

        private ObjectId OwnerId => AccountSession.TryGetUserId(Session, out var id)
            ? id
            : throw new InvalidOperationException("A signed-in account is required to access tasks.");

        private IMongoCollection<TaskItem> Tasks => DemoClock.IsDemo(Session) ? _demoTasks : _regularTasks;

        private FilterDefinition<TaskItem> OwnedTasks => Builders<TaskItem>.Filter.Eq(task => task.OwnerId, OwnerId);

        private FilterDefinition<TaskItem> OwnedTask(ObjectId id) =>
            OwnedTasks & Builders<TaskItem>.Filter.Eq(task => task.Id, id);

        public TaskService(IConfiguration configuration, IHttpContextAccessor context)
        {
            var settings = configuration.GetSection("MongoDBSettings");
            var connectionString = settings["AtlasURI"]
                ?? throw new InvalidOperationException("Missing 'MongoDBSettings:AtlasURI' in appsettings.");
            var databaseName = settings["DatabaseName"] ?? "PersonalManagement";
            _client = new MongoClient(connectionString);
            _context = context;
            var database = _client.GetDatabase(databaseName);
            _regularTasks = database.GetCollection<TaskItem>(nameof(PersonalManagementDbContext.TaskItems));
            _demoTasks = database.GetCollection<TaskItem>("GabaiDemoTasks");
        }

        public Task AddAsync(TaskItem task, CancellationToken cancellationToken)
        {
            task.OwnerId = OwnerId;
            return Tasks.InsertOneAsync(task, cancellationToken: cancellationToken);
        }

        public Task<List<TaskItem>> GetAllAsync(CancellationToken cancellationToken) =>
            Tasks.Find(OwnedTasks)
                .SortBy(task => task.Deadline)
                .ThenBy(task => task.Id)
                .ToListAsync(cancellationToken);

        public async Task<TaskItem?> FindAsync(ObjectId id, CancellationToken cancellationToken) =>
            await Tasks.Find(OwnedTask(id)).FirstOrDefaultAsync(cancellationToken);

        public async Task<bool> UpdateAsync(TaskItem task, CancellationToken cancellationToken)
        {
            var updates = Builders<TaskItem>.Update
                .Set(item => item.Name, task.Name)
                .Set(item => item.Note, task.Note)
                .Set(item => item.Difficulty, task.Difficulty)
                .Set(item => item.Duration, task.Duration)
                .Set(item => item.Priority, task.Priority)
                .Set(item => item.Kind, task.Kind)
                .Set(item => item.RoutineStartMinutes, task.RoutineStartMinutes)
                .Set(item => item.RoutineDays, task.RoutineDays)
                .Set(item => item.Deadline, task.Deadline);

            var result = await Tasks.UpdateOneAsync(OwnedTask(task.Id), updates,
                cancellationToken: cancellationToken);
            return result.MatchedCount != 0;
        }

        public async Task<bool> MarkDoneAsync(ObjectId id, CancellationToken cancellationToken)
        {
            var task = await FindAsync(id, cancellationToken);
            if (task is null)
                return false;

            var filter = Builders<TaskItem>.Filter;
            if (task.IsRoutine)
            {
                var now = DemoClock.Now(Session);
                var occurrence = OwnedTask(id) & filter.Eq(item => item.Kind, TaskKind.Routine)
                    & filter.AnyEq(item => item.RoutineDays, now.DayOfWeek);
                var completed = Builders<TaskItem>.Update.AddToSet(item => item.CompletedRoutineDates, TaskItem.RoutineDateKey(now));
                return (await Tasks.UpdateOneAsync(occurrence, completed, cancellationToken: cancellationToken)).MatchedCount != 0;
            }

            var update = Builders<TaskItem>.Update.Set(item => item.IsDone, true);
            var result = await Tasks.UpdateOneAsync(OwnedTask(id) & filter.Ne(item => item.Kind, TaskKind.Routine), update,
                cancellationToken: cancellationToken);
            return result.MatchedCount != 0;
        }

        public async Task<bool> DeleteAsync(ObjectId id, CancellationToken cancellationToken)
        {
            var result = await Tasks.DeleteOneAsync(OwnedTask(id), cancellationToken);
            return result.DeletedCount != 0;
        }

        public void Dispose() => _client.Dispose();
    }
}
