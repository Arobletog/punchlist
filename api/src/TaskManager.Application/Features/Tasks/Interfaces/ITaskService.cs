using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Tasks.Interfaces;

public interface ITaskService
{
    Task<IReadOnlyList<TaskDto>> ListAsync(TaskItemStatus? status, CancellationToken cancellationToken);

    Task<TaskDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<TaskDto> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);

    Task<TaskDto> UpdateAsync(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
