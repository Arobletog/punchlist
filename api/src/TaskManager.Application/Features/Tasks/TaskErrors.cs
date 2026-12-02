using TaskManager.Application.Exceptions;

namespace TaskManager.Application.Features.Tasks;

/// <summary>The failures the Tasks feature can end in, each with its stable code.</summary>
public static class TaskErrors
{
    public static NotFoundException NotFound() => new("task.not_found", "The task was not found.");
}
