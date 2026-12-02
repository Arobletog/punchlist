using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Infrastructure.Persistence;

/// <summary>
/// Turns the pending changes of a save into activity log entries, so every create, update and
/// delete is logged without any use case having to remember it. The entries are saved in the same
/// transaction as the changes they describe: there is never one without the other.
/// </summary>
internal static class ActivityRecorder
{
    /// <summary>
    /// The fields worth mentioning, by the name a person would use, in the order they are listed in
    /// an entry. Anything not here (audit stamps, confirmation tokens) is bookkeeping and is left
    /// out. Only names are logged, never values.
    /// </summary>
    private static readonly (string Property, string Label)[] Fields =
    [
        (nameof(TaskItem.Title), "title"),
        (nameof(TaskItem.Description), "description"),
        (nameof(TaskItem.Status), "status"),
        (nameof(TaskItem.DueDate), "due date"),
        (nameof(User.FullName), "name"),
        (nameof(User.Email), "email"),
        (nameof(User.Role), "role"),
        (nameof(User.PasswordHash), "password"),
        (nameof(User.PhotoKey), "photo"),
        (nameof(User.EmailConfirmedAt), "email confirmation")
    ];

    public static List<ActivityLogEntry> Describe(ChangeTracker changeTracker, DateTime now, ICurrentUser currentUser)
    {
        var entries = new List<ActivityLogEntry>();

        foreach (var entry in changeTracker.Entries<AuditableEntity>())
        {
            var action = entry.State switch
            {
                EntityState.Added => ActivityAction.Created,
                EntityState.Modified => ActivityAction.Updated,
                EntityState.Deleted => ActivityAction.Deleted,
                _ => (ActivityAction?)null
            };

            if (action is null)
            {
                continue;
            }

            var changes = action == ActivityAction.Updated ? DescribeChanges(entry) : null;

            // An update that only touched bookkeeping fields (a re-issued token, say) is not news.
            if (action == ActivityAction.Updated && changes is null)
            {
                continue;
            }

            entries.Add(ActivityLogEntry.Create(
                action.Value,
                entry.Entity.ActivityEntityType,
                (Guid?)entry.Property("Id").CurrentValue,
                entry.Entity.ActivityLabel(),
                changes,
                currentUser.UserIdOrNull,
                currentUser.Email,
                now));
        }

        return entries;
    }

    private static string? DescribeChanges(EntityEntry entry)
    {
        var modified = entry.Properties
            .Where(property => property.IsModified)
            .Select(property => property.Metadata.Name)
            .ToHashSet();

        var labels = Fields.Where(field => modified.Contains(field.Property)).Select(field => field.Label).ToList();

        return labels.Count == 0 ? null : string.Join(", ", labels);
    }
}
