using Microsoft.EntityFrameworkCore;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Infrastructure.Persistence.Repositories;

internal sealed class TaskRepository(AppDbContext context) : ITaskRepository
{
    public Task<TaskItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Tasks.FirstOrDefaultAsync(task => task.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TaskItem>> ListByOwnerAsync(
        Guid ownerId,
        TaskItemStatus? status,
        CancellationToken cancellationToken)
    {
        var query = context.Tasks.AsNoTracking().Where(task => task.OwnerId == ownerId);

        if (status.HasValue)
        {
            query = query.Where(task => task.Status == status.Value);
        }

        // Soonest due date first, tasks without a due date last, newest first as tie-breaker.
        return await query
            .OrderBy(task => task.DueDate == null)
            .ThenBy(task => task.DueDate)
            .ThenByDescending(task => task.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(TaskItem task) => context.Tasks.Add(task);

    public void Remove(TaskItem task) => context.Tasks.Remove(task);
}
