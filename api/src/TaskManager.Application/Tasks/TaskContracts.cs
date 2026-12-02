using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tasks;

public sealed record CreateTaskRequest(string Title, string? Description, DateOnly? DueDate);

public sealed record UpdateTaskRequest(string Title, string? Description, TaskItemStatus Status, DateOnly? DueDate);

/// <param name="UpdatedAt">When the task was last changed; equal to <paramref name="CreatedAt"/> until then.</param>
public sealed record TaskDto(
    Guid Id,
    string Title,
    string? Description,
    TaskItemStatus Status,
    DateOnly? DueDate,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TaskDto FromEntity(TaskItem task) =>
        new(task.Id, task.Title, task.Description, task.Status, task.DueDate, task.CreatedAt, task.ModifiedAt ?? task.CreatedAt);
}
