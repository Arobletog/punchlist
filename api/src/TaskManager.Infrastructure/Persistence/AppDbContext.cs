using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Activity;
using TaskManager.Domain.Common;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Activity;

namespace TaskManager.Infrastructure.Persistence;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IDateTimeProvider clock,
    ICurrentUser currentUser,
    IRequestContext requestContext,
    ActivityRecorder activityRecorder) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<ActivityLogEntry> ActivityLog => Set<ActivityLogEntry>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditInformation();
        RecordActivity();

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditInformation();
        RecordActivity();

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    /// <summary>
    /// Adds an activity log entry for every record this save creates, changes or deletes.
    /// See <see cref="ActivityRecorder"/>.
    /// </summary>
    private void RecordActivity() =>
        ActivityLog.AddRange(
            activityRecorder.Describe(ChangeTracker, clock.UtcNow, currentUser, requestContext.Client));

    /// <summary>
    /// The single place where audit fields are written. Every save goes through here, so a new
    /// record always gets its "created" stamps and a changed one always gets its "modified" stamps.
    /// The change tracker only reports an entity as modified when a value really changed, so saving
    /// an untouched entity leaves its stamps alone.
    /// </summary>
    private void ApplyAuditInformation()
    {
        var now = clock.UtcNow;
        var userId = currentUser.UserIdOrNull;

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.MarkCreated(now, userId);
                    break;
                case EntityState.Modified:
                    entry.Entity.MarkModified(now, userId);
                    break;
            }
        }
    }
}
