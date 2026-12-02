using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tasks;

public interface ITaskService
{
    Task<IReadOnlyList<TaskDto>> ListAsync(TaskItemStatus? status, CancellationToken cancellationToken);

    Task<Result<TaskDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TaskDto>> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken);

    Task<Result<TaskDto>> UpdateAsync(Guid id, UpdateTaskRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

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

    public async Task<Result<TaskDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await FindOwnedTaskAsync(id, cancellationToken);

        return task is null
            ? TaskErrors.NotFound
            : TaskDto.FromEntity(task);
    }

    public async Task<Result<TaskDto>> CreateAsync(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        if (await createValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var task = TaskItem.Create(
            currentUser.UserId,
            request.Title,
            request.Description,
            request.DueDate);

        tasks.Add(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<Result<TaskDto>> UpdateAsync(
        Guid id,
        UpdateTaskRequest request,
        CancellationToken cancellationToken)
    {
        if (await updateValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var task = await FindOwnedTaskAsync(id, cancellationToken);

        if (task is null)
        {
            return TaskErrors.NotFound;
        }

        task.UpdateDetails(request.Title, request.Description, request.DueDate);
        task.ChangeStatus(request.Status);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await FindOwnedTaskAsync(id, cancellationToken);

        if (task is null)
        {
            return TaskErrors.NotFound;
        }

        tasks.Remove(task);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private async Task<TaskItem?> FindOwnedTaskAsync(Guid id, CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(id, cancellationToken);

        return task is not null && task.IsOwnedBy(currentUser.UserId) ? task : null;
    }
}

public static class TaskErrors
{
    public static readonly Error NotFound = Error.NotFound("task.not_found", "The task was not found.");
}
