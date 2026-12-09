using Microsoft.EntityFrameworkCore;
using PersonalManagement.Models;

namespace PersonalManagement.Services
{
    public class PersonalManagementDbContext : DbContext
    {
        public DbSet<TaskItem> TaskItems { get; init; }

        public DbSet<User> Users { get; init; }

        public PersonalManagementDbContext(DbContextOptions<PersonalManagementDbContext> options)
            : base(options)
        {
            // A local standalone MongoDB has no replica set, so EF's automatic
            // transactions would fail on SaveChanges. Turn them off.
            // (Safe to remove if you use Atlas or a local replica set.)

        }

      protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TaskItem>();
            modelBuilder.Entity<User>();
        }
    }
}
