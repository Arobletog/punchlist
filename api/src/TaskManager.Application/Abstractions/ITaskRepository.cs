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
