using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Abstractions;

public interface ITaskRepository
{
    Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TaskItem>> ListByOwnerAsync(
        Guid ownerId,
        TaskItemStatus? status,
        CancellationToken cancellationToken);

    void Add(TaskItem task);

    void Remove(TaskItem task);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> ExistsByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>All users, ordered by name.</summary>
    Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken);

    void Add(User user);

    void Remove(User user);
}

/// <summary>What to show from the activity log. Null filters match everything.</summary>
public sealed record ActivityLogFilter(ActivityAction? Action, string? EntityType, int Page, int PageSize);

public sealed record ActivityLogPage(IReadOnlyList<ActivityLogEntry> Items, int TotalCount);

public interface IActivityLogRepository
{
    /// <summary>Newest entries first.</summary>
    Task<ActivityLogPage> ListAsync(ActivityLogFilter filter, CancellationToken cancellationToken);

    void Add(ActivityLogEntry entry);
}

/// <summary>
/// Commits the changes tracked by the repositories as a single transaction.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
