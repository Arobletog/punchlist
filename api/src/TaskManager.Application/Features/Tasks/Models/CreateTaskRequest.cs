namespace TaskManager.Application.Features.Tasks.Models;

public sealed record CreateTaskRequest(string Title, string? Description, DateOnly? DueDate);
