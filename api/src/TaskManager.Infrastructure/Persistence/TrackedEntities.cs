using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Activity;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// What this application wants in its activity log: which records, what to call them, and which of
/// their fields are worth mentioning. Following another entity is one more Track call here.
/// </summary>
internal static class TrackedEntities
{
    public static ActivityLogTracking Configure() => new ActivityLogTracking()
        .Track<TaskItem>(
            "Task",
            task => task.Title,
            (nameof(TaskItem.Title), "title"),
            (nameof(TaskItem.Description), "description"),
            (nameof(TaskItem.Status), "status"),
            (nameof(TaskItem.DueDate), "due date"))
        .Track<User>(
            "User",
            user => user.Email,
            (nameof(User.FullName), "name"),
            (nameof(User.Email), "email"),
            (nameof(User.Role), "role"),
            (nameof(User.PasswordHash), "password"),
            (nameof(User.PhotoKey), "photo"),
            (nameof(User.EmailConfirmedAt), "email confirmation"));
}
