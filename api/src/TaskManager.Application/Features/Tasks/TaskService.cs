using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Tasks.Interfaces;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Tasks;

/// <summary>
/// Task use cases. Every operation is scoped to the current user: a task that belongs to
/// someone else is reported as "not found" so its existence is never disclosed.
/// </summary>
public sealed class TaskService(
    ITaskRepository tasks,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<CreateTaskRequest> createValidator,
    IValidator<UpdateTaskRequest> updateValidator) : ITaskService
{
    public async Task<IReadOnlyList<TaskDto>> ListAsync(TaskItemStatus? status, CancellationToken cancellationToken)
    {
        var items = await tasks.ListByOwnerAsync(currentUser.UserId, status, cancellationToken);

        return items.Select(TaskDto.FromEntity).ToList();
    }

    public async Task<TaskDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await GetOwnedTaskAsync(id, cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        await createValidator.EnsureValidAsync(request, cancellationToken);

        var task = TaskItem.Create(
            currentUser.UserId,
            request.Title,
            request.Description,
            request.DueDate);

        tasks.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto> UpdateAsync(
        Guid id,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        await updateValidator.EnsureValidAsync(request, cancellationToken);

        var task = await GetOwnedTaskAsync(id, cancellationToken);

        task.UpdateDetails(request.Title, request.Description, request.DueDate);
        task.ChangeStatus(request.Status);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await GetOwnedTaskAsync(id, cancellationToken);

        tasks.Remove(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A missing task and somebody else's task get the same answer.</summary>
    private async Task<TaskItem> GetOwnedTaskAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, cancellationToken);

        return task is not null && task.IsOwnedBy(currentUser.UserId)
            ? task
            : throw TaskErrors.NotFound();
    }
}
