using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Tasks.Models;

public sealed record UpdateTaskRequest(string Title, string? Description, TaskItemStatus Status, DateOnly? DueDate);
