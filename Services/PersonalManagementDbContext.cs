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
        }

      protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<TaskItem>();
            modelBuilder.Entity<User>();
        }
    }
}
